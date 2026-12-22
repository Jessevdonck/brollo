using Brollo.Indexing.Texts;

namespace Brollo.Search;

// Scores for images and for words can't be compared, so only the positions in both lists count.
public static class ResultMerger
{
    // The usual value for this method (reciprocal rank fusion). It keeps the first place from deciding everything.
    private const double RankOffset = 60;

    public static IReadOnlyList<SearchResult> Merge(
        IReadOnlyList<SearchResult> seen,
        IReadOnlyList<TextMatch> spoken,
        IReadOnlyList<TextMatch> described,
        int maxFiles)
    {
        // Texts go first when two files are equal: a text with all the words is a sure match.
        var heard = ToResults(spoken, match => match.Text);
        var explained = ToResults(described, _ => null);
        return [.. Rank(heard).Concat(Rank(explained)).Concat(Rank(seen))
            .GroupBy(entry => entry.Result.FileId)
            .Select(file => file.OrderByDescending(entry => entry.Value).ToArray())
            .OrderByDescending(entries => entries.Sum(entry => entry.Value))
            .Take(maxFiles)
            .Select(entries => Combine([.. entries.Select(entry => entry.Result)]))];
    }

    private static IEnumerable<(SearchResult Result, double Value)> Rank(IReadOnlyList<SearchResult> results) =>
        results.Select((result, i) => (result, 1 / (RankOffset + i + 1)));

    private static SearchResult[] ToResults(IReadOnlyList<TextMatch> matches, Func<TextMatch, string?> getQuote) =>
        [.. matches.GroupBy(match => match.FileId).Select(file =>
        {
            var first = file.First();
            return new SearchResult(first.FileId, first.Path, first.Kind, null, MomentSelector.Select(
                file.Select(match => new Moment(match.Start, null, getQuote(match)))));
        })];

    // The list with the best position for this file comes first, so a video opens at that moment.
    private static SearchResult Combine(SearchResult[] results) => results[0] with
    {
        Score = results.Max(result => result.Score),
        Moments = MomentSelector.Select(results.SelectMany(result => result.Moments)),
    };
}
