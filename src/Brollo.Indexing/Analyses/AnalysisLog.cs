using Brollo.Indexing.Database;
using Brollo.Indexing.Media;

namespace Brollo.Indexing.Analyses;

// Remembers which files every analysis has done, so a stopped scan continues where it was.
internal sealed class AnalysisLog(IndexDatabase database)
{
    public IReadOnlyList<PendingFile> GetPending(string analysis, string model)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand(
            """
            SELECT id, path, kind FROM files
            WHERE NOT EXISTS (
                SELECT 1 FROM analyses
                WHERE analyses.file_id = files.id AND analyses.name = $name AND analyses.model = $model)
            ORDER BY path
            """,
            ("$name", analysis),
            ("$model", model));
        using var reader = command.ExecuteReader();
        var files = new List<PendingFile>();
        while (reader.Read())
        {
            files.Add(new PendingFile(reader.GetInt64(0), reader.GetString(1), (MediaKind)reader.GetInt32(2)));
        }

        return files;
    }

    public void MarkDone(long fileId, string analysis, string model)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand(
            "INSERT OR REPLACE INTO analyses (file_id, name, model) VALUES ($file, $name, $model)",
            ("$file", fileId),
            ("$name", analysis),
            ("$model", model));
        command.ExecuteNonQuery();
    }
}
