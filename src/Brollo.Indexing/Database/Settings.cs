using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Database;

// Facts about the index as a whole.
internal static class Settings
{
    public static string? Get(SqliteConnection connection, string name)
    {
        using var command = connection.CreateCommand("SELECT value FROM settings WHERE name = $name", ("$name", name));
        return (string?)command.ExecuteScalar();
    }

    public static void Set(SqliteConnection connection, string name, string value)
    {
        using var command = connection.CreateCommand(
            "INSERT OR REPLACE INTO settings (name, value) VALUES ($name, $value)", ("$name", name), ("$value", value));
        command.ExecuteNonQuery();
    }
}
