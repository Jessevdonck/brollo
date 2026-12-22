using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Database;

public static class IndexCopy
{
    // Also takes along what SQLite still has in a file next to the index, and leaves the index itself as it is.
    public static void Create(string indexPath, string copyPath)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = indexPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        connection.Open();
        Create(connection, copyPath);
    }

    internal static void Create(SqliteConnection connection, string copyPath)
    {
        var unfinished = $"{copyPath}.tmp";
        File.Delete(unfinished);
        using var copy = connection.CreateCommand("VACUUM INTO $path", ("$path", unfinished));
        copy.ExecuteNonQuery();
        File.Move(unfinished, copyPath, overwrite: true);
    }
}
