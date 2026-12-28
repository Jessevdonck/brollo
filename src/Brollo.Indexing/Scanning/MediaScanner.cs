using Brollo.Indexing.Media;

namespace Brollo.Indexing.Scanning;

public static class MediaScanner
{
    private static readonly Dictionary<string, MediaKind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = MediaKind.Photo,
        [".jpeg"] = MediaKind.Photo,
        [".png"] = MediaKind.Photo,
        [".webp"] = MediaKind.Photo,
        [".heic"] = MediaKind.Photo,
        [".mp4"] = MediaKind.Video,
        [".m4v"] = MediaKind.Video,
        [".mov"] = MediaKind.Video,
        [".mkv"] = MediaKind.Video,
        [".webm"] = MediaKind.Video,
        [".avi"] = MediaKind.Video,
        [".wmv"] = MediaKind.Video,
        [".mpg"] = MediaKind.Video,
        [".mpeg"] = MediaKind.Video,
        [".mts"] = MediaKind.Video,
        [".m2ts"] = MediaKind.Video,
        [".3gp"] = MediaKind.Video,
    };

    // The library of Photos on a Mac looks like a file there. Inside are copies and thumbnails without their names.
    private const string PhotosLibrary = ".photoslibrary";

    public static MediaKind GetKind(string path) => Kinds[Path.GetExtension(path)];

    public static ScanResult Scan(string root)
    {
        var rootFolder = new DirectoryInfo(root);
        var options = new EnumerationOptions { IgnoreInaccessible = false };
        var files = new List<MediaFile>();
        var unreadable = new List<string>();
        var pending = new Stack<DirectoryInfo>([rootFolder]);
        while (pending.TryPop(out var folder))
        {
            FileSystemInfo[] entries;
            try
            {
                entries = folder.GetFileSystemInfos("*", options);
            }
            catch (Exception exception) when (folder.FullName != rootFolder.FullName
                && (exception is IOException or UnauthorizedAccessException))
            {
                unreadable.Add(RelativePath(root, folder));
                continue;
            }

            foreach (var entry in entries)
            {
                // Links can loop back to a parent. OneDrive folders are reparse points without a link target.
                if (entry is DirectoryInfo subfolder)
                {
                    if (subfolder.LinkTarget is null && !IsPhotosLibrary(subfolder))
                    {
                        pending.Push(subfolder);
                    }
                }
                else if (entry is FileInfo file && Kinds.TryGetValue(file.Extension, out var kind))
                {
                    files.Add(new MediaFile(
                        RelativePath(root, file), kind, file.Length, file.LastWriteTimeUtc.Ticks));
                }
            }
        }

        files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        return new ScanResult(files, unreadable);
    }

    private static bool IsPhotosLibrary(DirectoryInfo folder) =>
        OperatingSystem.IsMacOS() && folder.Extension.Equals(PhotosLibrary, StringComparison.OrdinalIgnoreCase);

    private static string RelativePath(string root, FileSystemInfo entry) =>
        Path.GetRelativePath(root, entry.FullName).Replace(Path.DirectorySeparatorChar, '/');
}
