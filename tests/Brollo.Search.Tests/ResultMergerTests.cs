using Brollo.Indexing.Media;
using Brollo.Indexing.Texts;

namespace Brollo.Search.Tests;

public class ResultMergerTests
{
    [Fact]
    public void Files_that_are_seen_and_heard_come_first_and_then_heard_ones()
    {
        var results = ResultMerger.Merge([Seen(1, 10), Seen(2, 10)], [Heard(3, 5), Heard(2, 40)], [], maxFiles: 10);

        Assert.Equal([2, 3, 1], results.Select(result => result.FileId));
    }

    [Fact]
    public void A_video_opens_at_the_moment_with_the_best_position()
    {
        var results = ResultMerger.Merge([Seen(1, 10), Seen(2, 10)], [Heard(2, 40)], [], maxFiles: 10);

        Assert.Equal([40, 10], results.Single(result => result.FileId == 2).Moments.Select(m => m.Timestamp.TotalSeconds));
    }

    [Fact]
    public void A_moment_that_is_seen_and_heard_is_shown_once_with_its_text()
    {
        var results = ResultMerger.Merge([Seen(1, 10), Seen(2, 10)], [Heard(3, 5), Heard(1, 12)], [], maxFiles: 10);

        var moment = Assert.Single(results[0].Moments);
        Assert.Equal((1, 10, "words"), (results[0].FileId, moment.Timestamp.TotalSeconds, moment.Text));
    }

    [Fact]
    public void Descriptions_are_found_without_a_quote()
    {
        var results = ResultMerger.Merge([Seen(1, 10)], [], [Heard(2, 120)], maxFiles: 10);

        Assert.Equal([2, 1], results.Select(result => result.FileId));
        Assert.Equal(new Moment(TimeSpan.FromSeconds(120), null), Assert.Single(results[0].Moments));
    }

    [Fact]
    public void The_number_of_files_is_limited() =>
        Assert.Equal(2, ResultMerger.Merge([Seen(1, 1), Seen(2, 1)], [Heard(3, 1)], [], maxFiles: 2).Count);

    private static SearchResult Seen(long id, double seconds) =>
        new(id, $"{id}.mp4", MediaKind.Video, 0.5f, [new Moment(TimeSpan.FromSeconds(seconds), 0.5f)]);

    private static TextMatch Heard(long id, double seconds) =>
        new(id, $"{id}.mp4", MediaKind.Video, TimeSpan.FromSeconds(seconds), "words");
}
