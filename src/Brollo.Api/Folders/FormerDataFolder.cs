using Brollo.Indexing.Database;

namespace Brollo.Api.Folders;

// Brollo had another name before. This takes the indexes along, with the names of people in them.
public static class FormerDataFolder
{
    public const string Name = "Framefind";

    // Leaves the former folder as it is, so that one is the backup.
    public static void Copy(string formerFolder, string dataFolder)
    {
        var folders = new FolderList(dataFolder);
        var formerFolders = new FolderList(formerFolder).GetAll();
        if (folders.Exists || formerFolders.Count == 0)
        {
            return;
        }

        // The list is saved last. When something goes wrong before that, the next start tries it again.
        folders.Save([.. formerFolders.Select(known => known with
        {
            IndexPath = CopyIndex(known.IndexPath, formerFolder, dataFolder),
        })]);
    }

    private static string CopyIndex(string indexPath, string formerFolder, string dataFolder)
    {
        var relativePath = Path.GetRelativePath(formerFolder, indexPath);
        if (relativePath.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativePath))
        {
            return indexPath;
        }

        var newPath = Path.Combine(dataFolder, relativePath);
        if (File.Exists(indexPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(newPath)!);
            IndexCopy.Create(indexPath, newPath);
        }

        return newPath;
    }
}
