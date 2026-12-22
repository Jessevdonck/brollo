namespace Brollo.Indexing.People;

public sealed record FacePosition(long FileId, TimeSpan? Timestamp, FaceArea Area);
