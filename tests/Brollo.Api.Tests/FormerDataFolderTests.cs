using Brollo.Api.Folders;
using Microsoft.Data.Sqlite;

namespace Brollo.Api.Tests;

public sealed class FormerDataFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly string _former;
    private readonly string _data;

    public FormerDataFolderTests()
    {
        _former = Path.Combine(_root, "former");
        _data = Path.Combine(_root, "data");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_indexes_are_copied_and_the_former_folder_stays()
    {
        var index = CreateIndex(Path.Combine(_former, "index", "photos.db"), "Anna");
        var elsewhere = CreateIndex(Path.Combine(_root, "elsewhere.db"), "Bram");
        new FolderList(_former).Save([new("photos", index), new("other", elsewhere)]);

        // Brollo writes its log before it takes the indexes along.
        Directory.CreateDirectory(_data);
        File.WriteAllText(Path.Combine(_data, "log.txt"), "");
        FormerDataFolder.Copy(_former, _data);

        var copy = Path.Combine(_data, "index", "photos.db");
        Assert.Equal([new("photos", copy), new("other", elsewhere)], new FolderList(_data).GetAll());
        Assert.Equal("Anna", ReadName(copy));
        Assert.Equal("Anna", ReadName(index));
        Assert.Equal([new("photos", index), new("other", elsewhere)], new FolderList(_former).GetAll());
    }

    [Fact]
    public void Changes_that_are_not_in_the_index_file_yet_are_copied_too()
    {
        var index = CreateIndex(Path.Combine(_former, "index", "photos.db"), "Anna");
        new FolderList(_former).Save([new("photos", index)]);
        using var open = Open(index);
        Execute(open, "PRAGMA journal_mode = WAL");
        Execute(open, "UPDATE people SET name = 'Rose'");

        FormerDataFolder.Copy(_former, _data);

        Assert.Equal("Rose", ReadName(Path.Combine(_data, "index", "photos.db")));
    }

    [Fact]
    public void Indexes_are_only_copied_once()
    {
        var index = CreateIndex(Path.Combine(_former, "index", "photos.db"), "Anna");
        new FolderList(_former).Save([new("photos", index)]);
        FormerDataFolder.Copy(_former, _data);
        var copy = Path.Combine(_data, "index", "photos.db");
        using (var open = Open(copy))
        {
            Execute(open, "UPDATE people SET name = 'Rose'");
        }

        FormerDataFolder.Copy(_former, _data);

        Assert.Equal("Rose", ReadName(copy));
    }

    [Fact]
    public void An_index_that_can_not_be_copied_is_tried_again()
    {
        var index = Path.Combine(_former, "index", "photos.db");
        Directory.CreateDirectory(Path.GetDirectoryName(index)!);
        File.WriteAllText(index, "this is not an index, but it is long enough to be read as one");
        new FolderList(_former).Save([new("photos", index)]);

        Assert.Throws<SqliteException>(() => FormerDataFolder.Copy(_former, _data));
        Assert.False(new FolderList(_data).Exists);

        File.Delete(index);
        CreateIndex(index, "Anna");
        FormerDataFolder.Copy(_former, _data);
        Assert.Equal("Anna", ReadName(Path.Combine(_data, "index", "photos.db")));
    }

    [Fact]
    public void Nothing_happens_without_a_former_folder()
    {
        FormerDataFolder.Copy(_former, _data);

        Assert.False(Directory.Exists(_data));
    }

    private static string CreateIndex(string path, string name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var connection = Open(path);
        Execute(connection, $"CREATE TABLE people (name TEXT); INSERT INTO people VALUES ('{name}')");
        return path;
    }

    private static object? ReadName(string path)
    {
        using var connection = Open(path);
        return Execute(connection, "SELECT name FROM people");
    }

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        return connection;
    }

    private static object? Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
