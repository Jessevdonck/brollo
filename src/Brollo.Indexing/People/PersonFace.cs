using Brollo.Indexing.Media;

namespace Brollo.Indexing.People;

public sealed record PersonFace(long Id, long FileId, string Path, MediaKind Kind, TimeSpan? Timestamp);
