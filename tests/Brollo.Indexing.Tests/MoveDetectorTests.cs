using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;

namespace Brollo.Indexing.Tests;

public class MoveDetectorTests
{
    [Fact]
    public void A_file_with_the_same_size_and_time_has_moved() =>
        Assert.Equal([("a.jpg", "trip/b.jpg")], Find([File("a.jpg", 10, 1)], [File("trip/b.jpg", 10, 1)]));

    [Fact]
    public void Other_sizes_times_and_kinds_are_other_files() =>
        Assert.Empty(Find(
            [File("a.jpg", 10, 1)],
            [File("b.jpg", 11, 1), File("c.jpg", 10, 2), File("d.mp4", 10, 1, MediaKind.Video)]));

    [Fact]
    public void Names_tell_files_with_the_same_size_and_time_apart() =>
        Assert.Equal(
            [("old/a.jpg", "new/a.jpg"), ("old/b.jpg", "new/b.jpg")],
            Find(
                [File("old/a.jpg", 10, 1), File("old/b.jpg", 10, 1)],
                [File("new/b.jpg", 10, 1), File("new/a.jpg", 10, 1)]));

    [Fact]
    public void There_is_no_guess_between_two_candidates()
    {
        Assert.Empty(Find([File("a.jpg", 10, 1)], [File("b.jpg", 10, 1), File("c.jpg", 10, 1)]));
        Assert.Empty(Find([File("a.jpg", 10, 1), File("b.jpg", 10, 1)], [File("c.jpg", 10, 1)]));
        Assert.Empty(Find([File("a.jpg", 10, 1)], [File("x/a.jpg", 10, 1), File("y/a.jpg", 10, 1)]));
    }

    private static IEnumerable<(string, string)> Find(MediaFile[] missing, MediaFile[] added) =>
        MoveDetector.Find(missing, added).Select(move => (move.From.Path, move.To.Path));

    private static MediaFile File(string path, long size, long ticks, MediaKind kind = MediaKind.Photo) =>
        new(path, kind, size, ticks);
}
