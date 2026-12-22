namespace Brollo.Indexing.Media;

public sealed record IndexedFrame(
    long FileId, string Path, MediaKind Kind, TimeSpan? Timestamp, float[] Embedding);
