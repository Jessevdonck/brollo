namespace Brollo.Api.Folders;

public sealed class FolderBrowser
{
    private static readonly EnumerationOptions Visible = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = false,
    };

    // Without a folder, it lists the places to start from.
    public FolderListing List(string? folder)
    {
        if (folder is null)
        {
            return new FolderListing(null, null, GetStartFolders());
        }

        var current = new DirectoryInfo(FolderList.Normalize(folder));

        // Folders such as .config belong to programs, also when Windows does not hide them.
        var subfolders = current.GetDirectories("*", Visible)
            .Where(subfolder => !subfolder.Name.StartsWith('.'))
            .Select(subfolder => subfolder.FullName)
            .Order(StringComparer.CurrentCultureIgnoreCase);
        return new FolderListing(current.FullName, current.Parent?.FullName, [.. subfolders]);
    }

    private static string[] GetStartFolders()
    {
        var own = new[]
        {
            Environment.SpecialFolder.MyPictures,
            Environment.SpecialFolder.MyVideos,
            Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.UserProfile,
        }.Select(Environment.GetFolderPath);
        var drives = OperatingSystem.IsWindows()
            ? DriveInfo.GetDrives().Where(drive => drive.IsReady).Select(drive => drive.Name)
            : ["/"];
        return [.. own.Where(Directory.Exists).Concat(drives).Distinct()];
    }
}
