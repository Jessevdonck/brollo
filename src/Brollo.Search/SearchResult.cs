using Brollo.Indexing.Media;

namespace Brollo.Search;

// Only has a score when the image matches the search.
public sealed record SearchResult(
    long FileId, string Path, MediaKind Kind, float? Score, IReadOnlyList<Moment> Moments)
{
    // Changes together with the file. The page puts it in the address of a video, because Chrome can play a video it
    // already has without asking for a newer one.
    public string? Version { get; init; }
}
