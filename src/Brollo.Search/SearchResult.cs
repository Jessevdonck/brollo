using Brollo.Indexing;

namespace Brollo.Search;

// Only has a score when the image matches the search.
public sealed record SearchResult(
    long FileId, string Path, MediaKind Kind, float? Score, IReadOnlyList<Moment> Moments);
