using Brollo.Indexing.People;

namespace Brollo.Api.Thumbnails;

// What a thumbnail shows: the whole image, or only one face.
public sealed record ThumbnailView(TimeSpan Timestamp, ThumbnailSize Size, FaceArea? Face = null)
{
    public string FileName => Face is null
        ? $"{Milliseconds}-{Size}.jpg"
        : $"{Milliseconds}-face-{Part(Face.X)}-{Part(Face.Y)}.jpg";

    private long Milliseconds => (long)Timestamp.TotalMilliseconds;

    private static int Part(double position) => (int)Math.Round(position * 10_000);
}
