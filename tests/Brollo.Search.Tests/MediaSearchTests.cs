using Brollo.Indexing.Media;

namespace Brollo.Search.Tests;

public class MediaSearchTests
{
    private static readonly float[] Query = [1f, 0f];

    [Fact]
    public void Best_files_come_first_and_weak_matches_are_hidden()
    {
        var results = Search([Photo(1, 0.6f), Photo(2, 0.9f), Photo(3, 0.01f)]);

        Assert.Equal([2, 1], results.Select(result => result.FileId));
        Assert.All(results, result => Assert.Empty(result.Moments));
    }

    [Fact]
    public void A_video_appears_once_with_its_best_moments()
    {
        var results = Search([Frame(1, 0, 0.5f), Frame(1, 30, 0.8f), Frame(1, 60, 0.6f), Photo(2, 0.6f)]);

        Assert.Equal([1, 2], results.Select(result => result.FileId));
        Assert.Equal(0.8f, results[0].Score);
        Assert.Equal([30, 60, 0], Seconds(results[0]));
    }

    [Fact]
    public void Moments_close_to_a_better_one_are_left_out()
    {
        var results = Search([Frame(1, 10, 0.7f), Frame(1, 12, 0.9f), Frame(1, 14, 0.8f), Frame(1, 17, 0.6f)]);

        Assert.Equal([12, 17], Seconds(Assert.Single(results)));
    }

    [Fact]
    public void The_number_of_files_is_limited()
    {
        var results = Search([.. Enumerable.Range(1, 10).Select(id => Photo(id, id / 10f))], maxFiles: 3);

        Assert.Equal([10, 9, 8], results.Select(result => result.FileId));
    }

    [Fact]
    public void A_long_video_does_not_hide_other_files()
    {
        var results = Search([.. Enumerable.Range(0, 500).Select(i => Frame(1, i * 10, 0.9f)), Photo(2, 0.8f)]);

        Assert.Equal([1, 2], results.Select(result => result.FileId));
    }

    [Fact]
    public void Only_allowed_files_are_found_and_they_do_not_count_the_others()
    {
        var search = new MediaSearch(new InMemoryFrameSearch([Photo(1, 0.9f), Photo(2, 0.8f), Photo(3, 0.7f)]));

        var results = search.Search([Query], maxFiles: 1, minScore: 0.05f, new HashSet<long> { 2, 3 });

        Assert.Equal(2, Assert.Single(results).FileId);
    }

    [Fact]
    public void The_list_stops_where_matches_get_much_weaker_than_the_best()
    {
        IndexedFrame[] frames = [Photo(1, 0.9f), Photo(2, 0.6f), Photo(3, 0.5f)];
        var search = new MediaSearch(new InMemoryFrameSearch(frames));

        var filtered = search.Search([Query], maxFiles: 10, minScore: 0.05f, new HashSet<long> { 2, 3 });

        Assert.Equal([1, 2], Search(frames).Select(result => result.FileId));
        Assert.Equal(2, Assert.Single(filtered).FileId);
    }

    [Fact]
    public void With_two_queries_the_best_score_counts()
    {
        var search = new MediaSearch(new InMemoryFrameSearch([Photo(1, 0.6f), Photo(2, 0.02f), Photo(3, 0.8f)]));

        var results = search.Search([[0.5f, 0f], Query], maxFiles: 10, minScore: 0.05f);

        Assert.Equal([(3, 0.8f), (1, 0.6f)], results.Select(result => (result.FileId, result.Score!.Value)));
    }

    private static IReadOnlyList<SearchResult> Search(IndexedFrame[] frames, int maxFiles = 20) =>
        new MediaSearch(new InMemoryFrameSearch(frames)).Search([Query], maxFiles, minScore: 0.05f);

    private static IEnumerable<double> Seconds(SearchResult result) =>
        result.Moments.Select(moment => moment.Timestamp.TotalSeconds);

    private static IndexedFrame Photo(long id, float score) =>
        new(id, $"{id}.jpg", MediaKind.Photo, null, [score, 0f]);

    private static IndexedFrame Frame(long id, int second, float score) =>
        new(id, $"{id}.mp4", MediaKind.Video, TimeSpan.FromSeconds(second), [score, 0f]);
}
