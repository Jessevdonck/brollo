namespace Brollo.Faces;

public sealed record RecognizedFace(DetectedFace Face, float[] Embedding);
