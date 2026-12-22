using System.Numerics.Tensors;
using Brollo.Indexing.Media;

namespace Brollo.Search;

public sealed class InMemoryFrameSearch(IReadOnlyList<IndexedFrame> frames) : IFrameSearch
{
    // How high the scores of good matches are differs per query, so the best match decides where the list stops.
    private const float MinShareOfBest = 0.6f;

    public IReadOnlyList<FileMatches> Search(
        IReadOnlyList<float[]> queries, int maxFiles, float minScore, IReadOnlySet<long>? allowedFiles = null)
    {
        var matches = frames
            .AsParallel()
            .Select(frame => new FrameMatch(
                frame, queries.Max(query => TensorPrimitives.Dot(query, frame.Embedding))))
            .Where(match => match.Score >= minScore)
            .ToArray();
        if (matches.Length == 0)
        {
            return [];
        }

        // The best match of the whole library, so a filter never shows files that the full list leaves out.
        var limit = matches.Max(match => match.Score) * MinShareOfBest;
        return [.. matches
            .AsParallel()
            .Where(match => match.Score >= limit && allowedFiles?.Contains(match.Frame.FileId) != false)
            .GroupBy(match => match.Frame.FileId)
            .Select(file => new FileMatches(
                [.. file.OrderByDescending(match => match.Score).ThenBy(match => match.Frame.Timestamp)]))
            .OrderByDescending(file => file.Best.Score)
            .ThenBy(file => file.Best.Frame.Path, StringComparer.Ordinal)
            // A parallel Take reserves memory for the whole limit, also when there are few results.
            .AsSequential()
            .Take(maxFiles)];
    }
}
