using Microsoft.Data.Sqlite;

namespace Brollo.Indexing;

internal static class IndexBackup
{
    // Only the newest copy stays, because an index can be large.
    public static void Create(SqliteConnection connection, string indexPath, int version)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(indexPath))!;
        var name = Path.GetFileNameWithoutExtension(indexPath);
        var backup = Path.Combine(folder, $"{name}.v{version}.backup");
        IndexCopy.Create(connection, backup);

        foreach (var older in Directory.GetFiles(folder, $"{name}.v*.backup").Where(path => path != backup))
        {
            File.Delete(older);
        }
    }
}
