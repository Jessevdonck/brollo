using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Database;

internal static class SqliteExtensions
{
    public static SqliteCommand CreateCommand(
        this SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        // The connection's own method also attaches the current transaction.
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
