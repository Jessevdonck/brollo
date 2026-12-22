namespace Brollo.Indexing;

public sealed record PersonFace(long Id, long FileId, string Path, MediaKind Kind, TimeSpan? Timestamp);
