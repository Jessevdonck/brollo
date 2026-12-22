namespace Brollo.Faces;

public interface IFaceRecognizer : IDisposable
{
    IReadOnlyList<RecognizedFace> Recognize(RgbImage image);
}
