using Brollo.Indexing.Media;

namespace Brollo.Indexing.Scanning;

public sealed record ScanResult(IReadOnlyList<MediaFile> Files, IReadOnlyList<string> UnreadableFolders)
{
    public bool IsInUnreadableFolder(string path) =>
        UnreadableFolders.Any(folder => path.StartsWith(folder + '/', StringComparison.Ordinal));
}
