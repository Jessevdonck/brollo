namespace Brollo.Indexing.Scanning;

public sealed record IndexingResult(
    int Analyzed,
    int Unchanged,
    int Removed,
    IReadOnlyList<SkippedFile> Skipped,
    IReadOnlyList<string> UnreadableFolders);
