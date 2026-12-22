namespace Brollo.Indexing;

internal sealed record PendingFile(long Id, string Path, MediaKind Kind);
