using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Indexing.Places;
using Brollo.Indexing.Scanning;
using Brollo.Video;

namespace Brollo.Indexing.Details;

// Reads when and where a photo or video was made.
public sealed class DetailsAnalysis(DetailsIndex index, IVideoMetadataReader videos, PlaceNaming? places) : IMediaAnalysis
{
    public string Name => "details";

    public string Model => "2";

    public bool Supports(MediaKind kind) => true;

    public void Analyze(long fileId, string path, CancellationToken cancellationToken)
    {
        var (takenAt, position) = MediaKindDetector.Detect(path) == MediaKind.Video
            ? VideoDetailsParser.Parse(videos.Read(path, cancellationToken))
            : PhotoDetailsReader.Read(path);
        index.Save(fileId, new MediaDetails(takenAt ?? File.GetLastWriteTime(path), position, takenAt is not null));
    }

    public void Complete(CancellationToken cancellationToken) => places?.Update(cancellationToken);

    public void Unload()
    {
    }
}
