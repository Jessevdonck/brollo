using Brollo.Indexing.Media;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Thumbnails;

// Every version of a file has its own folder, so thumbnails of a changed or removed file are easy to find.
public sealed class ThumbnailStore(IOptions<LibraryOptions> options)
{
    public string FolderFor(long fileId, long modifiedTicks) =>
        Path.Combine(options.Value.ThumbnailFolder, $"{fileId % 256:x2}", FolderName(fileId, modifiedTicks));

    public void RemoveStale(MediaIndex index)
    {
        if (!Directory.Exists(options.Value.ThumbnailFolder))
        {
            return;
        }

        var current = index.GetFileVersions()
            .Select(file => FolderName(file.FileId, file.ModifiedTicks))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var group in Directory.GetDirectories(options.Value.ThumbnailFolder))
        {
            foreach (var folder in Directory.GetDirectories(group))
            {
                if (!current.Contains(Path.GetFileName(folder)))
                {
                    TryDelete(folder);
                }
            }
        }
    }

    private static string FolderName(long fileId, long modifiedTicks) => $"{fileId}-{modifiedTicks:x}";

    private static void TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program has a thumbnail open. The next scan tries again.
        }
    }
}
