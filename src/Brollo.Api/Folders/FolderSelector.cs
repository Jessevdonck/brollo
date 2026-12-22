namespace Brollo.Api.Folders;

public static class FolderSelector
{
    // A folder chosen on the page goes before the one in the settings, and that one before the last used folder.
    public static void Apply(LibraryOptions options, FolderList folders, string? chosen)
    {
        var isConfigured = chosen is null && options.MediaFolder.Length > 0;
        var folder = isConfigured ? options.MediaFolder : chosen ?? FindLastUsed(folders);
        if (folder is null)
        {
            return;
        }

        options.MediaFolder = folder;

        // The index in the settings belongs to the folder in the settings.
        if (!isConfigured || options.IndexPath.Length == 0)
        {
            options.IndexPath = folders.GetIndexPath(folder);
        }

        if (Directory.Exists(folder) && options.IsIndexOutsideMediaFolder)
        {
            folders.Remember(folder, options.IndexPath);
        }
    }

    // On a drive that is not connected, the folder is missing. The page then asks for a folder.
    private static string? FindLastUsed(FolderList folders) =>
        folders.GetAll().FirstOrDefault() is { } last && Directory.Exists(last.Path) ? last.Path : null;
}
