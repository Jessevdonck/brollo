using System.Text.Json;
using System.Text.RegularExpressions;
using Brollo.Indexing.Database;
using Brollo.Indexing.Media;

namespace Brollo.Indexing.Texts;

// Texts that belong to a moment in a video. The table of the texts has a word index with the same name and "_words".
public abstract partial class TextIndex(MediaIndex index, string table)
{
    // Long enough words also match longer forms, such as "forest" and "forests".
    private const int MinPrefixLength = 4;

    private readonly IndexDatabase _database = index.Database;

    public void Save(long fileId, IEnumerable<TimedText> texts)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var delete = connection.CreateCommand($"DELETE FROM {table} WHERE file_id = $file", ("$file", fileId));
        delete.ExecuteNonQuery();
        foreach (var text in texts)
        {
            using var insert = connection.CreateCommand(
                $"INSERT INTO {table} (file_id, start_ms, end_ms, text) VALUES ($file, $start, $end, $text)",
                ("$file", fileId),
                ("$start", (long)text.Start.TotalMilliseconds),
                ("$end", (long)text.End.TotalMilliseconds),
                ("$text", text.Text));
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<TimedText> Get(long fileId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            $"SELECT start_ms, end_ms, text FROM {table} WHERE file_id = $file ORDER BY start_ms", ("$file", fileId));
        using var reader = command.ExecuteReader();
        var texts = new List<TimedText>();
        while (reader.Read())
        {
            texts.Add(new TimedText(
                TimeSpan.FromMilliseconds(reader.GetInt64(0)),
                TimeSpan.FromMilliseconds(reader.GetInt64(1)),
                reader.GetString(2)));
        }

        return texts;
    }

    // Finds texts with all the words, best match first. Without allowed files, it searches in every file.
    public IReadOnlyList<TextMatch> Search(string query, int limit, IReadOnlySet<long>? allowedFiles = null)
    {
        var words = Word().Matches(query).Select(word => ToSearchTerm(word.Value)).ToArray();
        if (words.Length == 0)
        {
            return [];
        }

        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            $"""
            SELECT files.id, files.path, files.kind, texts.start_ms, texts.text
            FROM {table}_words
            JOIN {table} AS texts ON texts.id = {table}_words.rowid
            JOIN files ON files.id = texts.file_id
            WHERE {table}_words MATCH $words
                AND ($files IS NULL OR texts.file_id IN (SELECT value FROM json_each($files)))
            ORDER BY {table}_words.rank, files.path, texts.start_ms
            LIMIT $limit
            """,
            ("$words", string.Join(' ', words)),
            ("$files", allowedFiles is null ? null : JsonSerializer.Serialize(allowedFiles)),
            ("$limit", limit));
        using var reader = command.ExecuteReader();
        var matches = new List<TextMatch>();
        while (reader.Read())
        {
            matches.Add(new TextMatch(
                reader.GetInt64(0),
                reader.GetString(1),
                (MediaKind)reader.GetInt32(2),
                TimeSpan.FromMilliseconds(reader.GetInt64(3)),
                reader.GetString(4)));
        }

        return matches;
    }

    // The quotes stop SQLite from reading words such as "not" as an operator.
    private static string ToSearchTerm(string word) => word.Length >= MinPrefixLength ? $"\"{word}\"*" : $"\"{word}\"";

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex Word();
}
