namespace Brollo.Indexing;

public sealed record FacePosition(long FileId, TimeSpan? Timestamp, FaceArea Area);
