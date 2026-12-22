namespace Brollo.Indexing;

// The quality is higher for larger and clearer faces.
public sealed record FoundFace(TimeSpan? Timestamp, FaceArea Area, double Quality, float[] Embedding);
