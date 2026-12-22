using Brollo.Indexing.Media;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Tests;

public sealed class IndexMigrationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    private string Database => Path.Combine(_root, "media.db");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void An_old_photo_index_opens_empty()
    {
        Execute(
            """
            CREATE TABLE settings (name TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE photos (
                path TEXT PRIMARY KEY,
                size INTEGER NOT NULL,
                modified_ticks INTEGER NOT NULL,
                embedding BLOB NOT NULL
            );
            INSERT INTO settings VALUES ('model', 'test-model');
            INSERT INTO photos VALUES ('red.png', 1, 1, x'7F00');
            """);

        var index = new MediaIndex(Database, "test-model");

        Assert.Empty(index.GetFiles());
        Assert.Empty(index.GetFrames());
        Assert.Equal(0L, Execute("SELECT count(*) FROM sqlite_master WHERE name = 'photos'"));
    }

    [Fact]
    public void An_index_from_a_newer_version_is_refused()
    {
        Execute("PRAGMA user_version = 1000");

        Assert.Throws<InvalidOperationException>(() => new MediaIndex(Database, "test-model"));
    }

    [Fact]
    public void An_index_is_copied_before_an_update_changes_it()
    {
        _ = new MediaIndex(Database, "test-model");
        Assert.Empty(FindBackups());
        Execute(
            """
            INSERT INTO files (path, kind, size, modified_ticks) VALUES ('red.png', 0, 1, 1);
            DROP TABLE file_places;
            DROP TABLE places;
            ALTER TABLE details DROP COLUMN is_own_date;
            PRAGMA user_version = 6;
            """);
        File.WriteAllText(Path.Combine(_root, "media.v5.backup"), "an older copy");
        File.WriteAllText(Path.Combine(_root, "other.v5.backup"), "the copy of another index");

        Assert.Single(new MediaIndex(Database, "test-model").GetFiles());

        var backup = Path.Combine(_root, "media.v6.backup");
        Assert.Equal([backup, Path.Combine(_root, "other.v5.backup")], FindBackups());
        Assert.Equal(6L, Execute("PRAGMA user_version", backup));
        Assert.Equal(1L, Execute("SELECT count(*) FROM files", backup));
        Assert.Equal(7L, Execute("PRAGMA user_version"));
    }

    private string[] FindBackups() => [.. Directory.GetFiles(_root, "*.backup*").Order()];

    private object? Execute(string sql, string? database = null)
    {
        using var connection = new SqliteConnection($"Data Source={database ?? Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
