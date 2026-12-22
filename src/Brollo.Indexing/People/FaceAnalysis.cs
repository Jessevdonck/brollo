using Brollo.Faces;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Video;

namespace Brollo.Indexing.People;

public sealed class FaceAnalysis(
    MediaIndex media,
    FaceIndex faces,
    PersonGrouping people,
    IVideoStillReader videos,
    string model,
    Func<IFaceRecognizer> createRecognizer) : IMediaAnalysis
{
    internal const string AnalysisName = "faces";

    private const int VideoFrameSize = 1280;

    private IFaceRecognizer? _recognizer;

    public string Name => AnalysisName;

    public string Model => model;

    public bool Supports(MediaKind kind) => true;

    public void Analyze(long fileId, string path, CancellationToken cancellationToken)
    {
        _recognizer ??= createRecognizer();
        var found = new List<FoundFace>();
        foreach (var timestamp in media.GetTimestamps(fileId))
        {
            if (Load(path, timestamp, cancellationToken) is { } image)
            {
                found.AddRange(_recognizer.Recognize(image).Select(face => ToFoundFace(face, image, timestamp)));
            }
        }

        faces.Save(fileId, found);
    }

    public void Complete(CancellationToken cancellationToken) =>
        people.Update(Name, Model, cancellationToken);

    public void Unload()
    {
        _recognizer?.Dispose();
        _recognizer = null;
    }

    private RgbImage? Load(string path, TimeSpan? timestamp, CancellationToken cancellationToken)
    {
        if (timestamp is not { } time)
        {
            using var photo = File.OpenRead(path);
            return RgbImage.Load(photo);
        }

        var frame = videos.ReadAsync(path, time, VideoFrameSize, cancellationToken).GetAwaiter().GetResult();
        return frame is null ? null : RgbImage.Load(new MemoryStream(frame));
    }

    private static FoundFace ToFoundFace(RecognizedFace recognized, RgbImage image, TimeSpan? timestamp)
    {
        var face = recognized.Face;
        var area = new FaceArea(
            face.X / image.Width, face.Y / image.Height, face.Width / image.Width, face.Height / image.Height);
        return new FoundFace(timestamp, area, face.Width * face.Score, recognized.Embedding);
    }
}
