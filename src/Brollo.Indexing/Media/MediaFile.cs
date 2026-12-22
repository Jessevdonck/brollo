namespace Brollo.Indexing.Media;

public sealed record MediaFile(string Path, MediaKind Kind, long Size, long ModifiedTicks);
