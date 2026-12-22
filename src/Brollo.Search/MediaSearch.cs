namespace Brollo.Search;

public sealed class MediaSearch(IFrameSearch frames)
{
    public IReadOnlyList<SearchResult> Search(
        IReadOnlyList<float[]> queries, int maxFiles, float minScore, IReadOnlySet<long>? allowedFiles = null) =>
        [.. frames.Search(queries, maxFiles, minScore, allowedFiles).Select(ToResult)];

    private static SearchResult ToResult(FileMatches file)
    {
        var (frame, score) = file.Best;
        var moments = file.Frames
            .Where(match => match.Frame.Timestamp is not null)
            .Select(match => new Moment(match.Frame.Timestamp!.Value, match.Score));
        return new SearchResult(frame.FileId, frame.Path, frame.Kind, score, MomentSelector.Select(moments));
    }
}
