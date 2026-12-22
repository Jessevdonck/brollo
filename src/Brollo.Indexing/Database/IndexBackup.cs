using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Database;

internal static class IndexBackup
{
    private const int MaxCopiesWithNames = 3;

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

    // Another drive can have the same letter and folder. More than one copy stays, so naming people on that drive does
    // not push out the copy with the names of the first one.
    public static string CreateBeforeRemoval(SqliteConnection connection, string indexPath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(indexPath))!;
        var name = Path.GetFileNameWithoutExtension(indexPath);
        var time = DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture);
        var backup = Path.Combine(folder, $"{name}.names-{time}.backup");
        IndexCopy.Create(connection, backup);

        var copies = Directory.GetFiles(folder, $"{name}.names-*.backup").OrderDescending(StringComparer.Ordinal);
        foreach (var older in copies.Skip(MaxCopiesWithNames))
        {
            File.Delete(older);
        }

        return backup;
    }
}
