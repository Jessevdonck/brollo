using Brollo.Indexing.Database;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Media;

public sealed class MediaIndex(string databasePath, string model)
{
    // A scan that is stopped halfway continues in the next one. This keeps those from pushing out the first copy.
    private const string ReplacingFiles = "replacing_files";

    private readonly IndexDatabase _database = new(databasePath, model);

    internal IndexDatabase Database => _database;

    // Only names can't be found again by a scan. Returns the path of the copy, or null when nobody has a name or there
    // already is a copy from before the files were replaced.
    public string? BackUpNames()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT EXISTS (SELECT 1 FROM people JOIN faces ON faces.person_id = people.id WHERE people.name IS NOT NULL)");
        if ((long)command.ExecuteScalar()! == 0 || Settings.Get(connection, ReplacingFiles) == "1")
        {
            return null;
        }

        var backup = IndexBackup.CreateBeforeRemoval(connection, databasePath);
        Settings.Set(connection, ReplacingFiles, "1");
        return backup;
    }

    public void FinishReplacingFiles()
    {
        using var connection = _database.Open();
        if (Settings.Get(connection, ReplacingFiles) == "1")
        {
            Settings.Set(connection, ReplacingFiles, "0");
        }
    }

    public IReadOnlyList<MediaFile> GetFiles()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand("SELECT path, kind, size, modified_ticks FROM files");
        using var reader = command.ExecuteReader();
        var files = new List<MediaFile>();
        while (reader.Read())
        {
            files.Add(ReadFile(reader));
        }

        return files;
    }

    public IReadOnlyList<(long FileId, long ModifiedTicks)> GetFileVersions()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand("SELECT id, modified_ticks FROM files");
        using var reader = command.ExecuteReader();
        var versions = new List<(long, long)>();
        while (reader.Read())
        {
            versions.Add((reader.GetInt64(0), reader.GetInt64(1)));
        }

        return versions;
    }

    public IReadOnlyDictionary<long, string> GetContentVersions(IEnumerable<long> fileIds)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand("SELECT modified_ticks, size FROM files WHERE id = $id");
        var id = command.Parameters.Add("$id", SqliteType.Integer);
        var versions = new Dictionary<long, string>();
        foreach (var fileId in fileIds)
        {
            id.Value = fileId;
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                versions[fileId] = $"{reader.GetInt64(0):x}-{reader.GetInt64(1):x}";
            }
        }

        return versions;
    }

    public IReadOnlySet<long> GetFilesOfKind(MediaKind kind)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand("SELECT id FROM files WHERE kind = $kind", ("$kind", (int)kind));
        using var reader = command.ExecuteReader();
        var files = new HashSet<long>();
        while (reader.Read())
        {
            files.Add(reader.GetInt64(0));
        }

        return files;
    }

    public IReadOnlyList<(long Id, MediaFile File)> GetNewestFiles(IReadOnlySet<long>? fileIds, int limit)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            """
            SELECT path, kind, size, modified_ticks, id
            FROM files LEFT JOIN details ON details.file_id = files.id
            ORDER BY coalesce(taken_ticks, modified_ticks) DESC, path
            """);
        using var reader = command.ExecuteReader();
        var files = new List<(long, MediaFile)>();
        while (files.Count < limit && reader.Read())
        {
            if (fileIds?.Contains(reader.GetInt64(4)) != false)
            {
                files.Add((reader.GetInt64(4), ReadFile(reader)));
            }
        }

        return files;
    }

    public MediaFile? FindFile(long fileId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT path, kind, size, modified_ticks FROM files WHERE id = $id", ("$id", fileId));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadFile(reader) : null;
    }

    public IReadOnlyList<IndexedFrame> GetFrames()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            """
            SELECT files.id, files.path, files.kind, frames.timestamp_ms, frames.embedding
            FROM frames JOIN files ON files.id = frames.file_id
            ORDER BY files.path, frames.timestamp_ms
            """);
        using var reader = command.ExecuteReader();
        var frames = new List<IndexedFrame>();
        while (reader.Read())
        {
            frames.Add(new IndexedFrame(
                reader.GetInt64(0),
                reader.GetString(1),
                (MediaKind)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : TimeSpan.FromMilliseconds(reader.GetInt64(3)),
                CompactVector.FromBytes(reader.GetFieldValue<byte[]>(4))));
        }

        return frames;
    }

    // A photo has one frame without a time.
    public IReadOnlyList<TimeSpan?> GetTimestamps(long fileId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT timestamp_ms FROM frames WHERE file_id = $file ORDER BY timestamp_ms", ("$file", fileId));
        using var reader = command.ExecuteReader();
        var timestamps = new List<TimeSpan?>();
        while (reader.Read())
        {
            timestamps.Add(reader.IsDBNull(0) ? null : TimeSpan.FromMilliseconds(reader.GetInt64(0)));
        }

        return timestamps;
    }

    public void Save(IEnumerable<(MediaFile File, IReadOnlyList<FrameEmbedding> Frames)> analyzed)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        foreach (var (file, frames) in analyzed)
        {
            var fileId = SaveFile(connection, file);
            DeleteAnalyses(connection, fileId);
            foreach (var frame in frames)
            {
                InsertFrame(connection, fileId, frame);
            }
        }

        transaction.Commit();
    }

    public void Move(IReadOnlyCollection<FileMove> moves)
    {
        if (moves.Count == 0)
        {
            return;
        }

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        foreach (var move in moves)
        {
            using var command = connection.CreateCommand(
                "UPDATE files SET path = $to WHERE path = $from", ("$from", move.From.Path), ("$to", move.To.Path));
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void Remove(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        foreach (var path in paths)
        {
            DeleteFile(connection, path);
        }

        transaction.Commit();
    }

    private static void DeleteFile(SqliteConnection connection, string path)
    {
        using var command = connection.CreateCommand("DELETE FROM files WHERE path = $path", ("$path", path));
        command.ExecuteNonQuery();
    }

    private static MediaFile ReadFile(SqliteDataReader reader) =>
        new(reader.GetString(0), (MediaKind)reader.GetInt32(1), reader.GetInt64(2), reader.GetInt64(3));

    private static long SaveFile(SqliteConnection connection, MediaFile file)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO files (path, kind, size, modified_ticks)
            VALUES ($path, $kind, $size, $modified)
            ON CONFLICT (path) DO UPDATE SET
                kind = excluded.kind, size = excluded.size, modified_ticks = excluded.modified_ticks
            RETURNING id
            """,
            ("$path", file.Path),
            ("$kind", (int)file.Kind),
            ("$size", file.Size),
            ("$modified", file.ModifiedTicks));
        return (long)command.ExecuteScalar()!;
    }

    // Nothing that was found in the old version of a file is right for the new one. Old faces stay until the next
    // analysis replaces them, because it needs them to keep the names of people.
    private static void DeleteAnalyses(SqliteConnection connection, long fileId)
    {
        using var command = connection.CreateCommand(
            """
            DELETE FROM frames WHERE file_id = $file;
            DELETE FROM speech WHERE file_id = $file;
            DELETE FROM descriptions WHERE file_id = $file;
            DELETE FROM details WHERE file_id = $file;
            DELETE FROM analyses WHERE file_id = $file;
            """,
            ("$file", fileId));
        command.ExecuteNonQuery();
    }

    private static void InsertFrame(SqliteConnection connection, long fileId, FrameEmbedding frame)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO frames (file_id, timestamp_ms, embedding)
            VALUES ($file, $timestamp, $embedding)
            """,
            ("$file", fileId),
            ("$timestamp", (long?)frame.Timestamp?.TotalMilliseconds),
            ("$embedding", CompactVector.ToBytes(frame.Embedding)));
        command.ExecuteNonQuery();
    }
}
