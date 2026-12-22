using System.Numerics.Tensors;
using Brollo.Faces;
using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.People;

public sealed class FaceIndex(MediaIndex index)
{
    private readonly IndexDatabase _database = index.Database;

    public void Save(long fileId, IReadOnlyCollection<FoundFace> faces)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        var known = ReadKnownFaces(connection, fileId);
        var found = faces.Select(face => (Face: face, Person: FindPerson(known, face.Embedding))).ToArray();
        var missed = IsAnalyzed(connection, fileId) ? FindMissedFaces(known, found) : [];
        foreach (var old in known.Where(face => !missed.Contains(face)))
        {
            Delete(connection, old.Id);
        }

        foreach (var (face, person) in found)
        {
            using var insert = connection.CreateCommand(
                """
                INSERT INTO faces (file_id, person_id, timestamp_ms, x, y, width, height, quality, embedding)
                VALUES ($file, $person, $timestamp, $x, $y, $width, $height, $quality, $embedding)
                """,
                ("$file", fileId),
                ("$person", person),
                ("$timestamp", (long?)face.Timestamp?.TotalMilliseconds),
                ("$x", face.Area.X),
                ("$y", face.Area.Y),
                ("$width", face.Area.Width),
                ("$height", face.Area.Height),
                ("$quality", face.Quality),
                ("$embedding", CompactVector.ToBytes(face.Embedding)));
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public FacePosition? Find(long faceId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT file_id, timestamp_ms, x, y, width, height FROM faces WHERE id = $face", ("$face", faceId));
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new FacePosition(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? null : TimeSpan.FromMilliseconds(reader.GetInt64(1)),
                new FaceArea(reader.GetDouble(2), reader.GetDouble(3), reader.GetDouble(4), reader.GetDouble(5)))
            : null;
    }

    // A changed file has no analyses anymore, and then its old faces can be wrong.
    private static bool IsAnalyzed(SqliteConnection connection, long fileId)
    {
        using var command = connection.CreateCommand(
            "SELECT 1 FROM analyses WHERE file_id = $file AND name = $name",
            ("$file", fileId),
            ("$name", FaceAnalysis.AnalysisName));
        return command.ExecuteScalar() is not null;
    }

    // Another model can miss a face that the user confirmed. Then the old face stays, so the person does not disappear.
    private static HashSet<KnownFace> FindMissedFaces(
        List<KnownFace> known, IReadOnlyCollection<(FoundFace Face, long? Person)> found) =>
        [.. known.Where(old => old.IsConfirmed
            && found.All(face => face.Person != old.PersonId && face.Face.Embedding.Length == old.Embedding.Length))];

    private static void Delete(SqliteConnection connection, long faceId)
    {
        using var command = connection.CreateCommand("DELETE FROM faces WHERE id = $face", ("$face", faceId));
        command.ExecuteNonQuery();
    }

    private static List<KnownFace> ReadKnownFaces(SqliteConnection connection, long fileId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT faces.id, faces.person_id, coalesce(people.is_confirmed, 0), faces.embedding
            FROM faces LEFT JOIN people ON people.id = faces.person_id
            WHERE faces.file_id = $file
            """,
            ("$file", fileId));
        using var reader = command.ExecuteReader();
        var faces = new List<KnownFace>();
        while (reader.Read())
        {
            faces.Add(new KnownFace(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? null : reader.GetInt64(1),
                reader.GetBoolean(2),
                CompactVector.FromBytes(reader.GetFieldValue<byte[]>(3))));
        }

        return faces;
    }

    // Keeps people and their names when a file is analyzed again.
    private static long? FindPerson(List<KnownFace> known, float[] embedding)
    {
        var similar = known
            .Where(face => face.PersonId is not null)
            .Where(face => face.Embedding.Length == embedding.Length) // Another model can use another length.
            .Select(face => (face.PersonId, Similarity: TensorPrimitives.Dot(face.Embedding, embedding)))
            .Where(face => face.Similarity >= FaceGrouper.MinSimilarity)
            .ToArray();
        return similar.Length > 0 ? similar.MaxBy(face => face.Similarity).PersonId : null;
    }

    private sealed record KnownFace(long Id, long? PersonId, bool IsConfirmed, float[] Embedding);
}
