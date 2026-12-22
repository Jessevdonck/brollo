namespace Brollo.Faces;

public sealed class FaceRecognizer(string detectorPath, string encoderPath) : IFaceRecognizer
{
    // Smaller faces are too vague to tell people apart.
    private const float MinWidth = 30;

    private readonly FaceDetector _detector = new(detectorPath);
    private readonly FaceEncoder _encoder = new(encoderPath);

    public IReadOnlyList<RecognizedFace> Recognize(RgbImage image) =>
        [.. _detector.Detect(image)
            .Where(face => face.Width >= MinWidth)
            .Select(face => new RecognizedFace(face, _encoder.Embed(image, face)))];

    public void Dispose()
    {
        _detector.Dispose();
        _encoder.Dispose();
    }
}
