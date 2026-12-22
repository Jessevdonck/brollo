using Brollo.Api.Search;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;

namespace Brollo.Api.Tests;

public sealed class FileBrowserTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void New_files_come_first_and_videos_open_at_the_clearest_face()
    {
        var index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        var people = new PersonIndex(index);
        index.Save(
        [
            (new MediaFile("old.jpg", MediaKind.Photo, 1, 1), [new FrameEmbedding(null, [1f, 0f])]),
            (new MediaFile("new.mp4", MediaKind.Video, 1, 2), [new FrameEmbedding(TimeSpan.Zero, [1f, 0f])]),
        ]);
        var files = index.GetFrames().ToDictionary(frame => frame.Path, frame => frame.FileId);
        var faces = new FaceIndex(index);
        faces.Save(files["old.jpg"], [Face(null, 1)]);
        faces.Save(files["new.mp4"], [Face(TimeSpan.FromSeconds(3), 1), Face(TimeSpan.FromSeconds(40), 9)]);
        var person = people.MoveFaces([1, 2, 3], "Anna")!.Value;

        var results = new FileBrowser(index, people).Browse(people.GetFilesWithAll([person]), [person], maxFiles: 10);

        Assert.Equal(["new.mp4", "old.jpg"], results.Select(result => result.Path));
        Assert.Equal([40, 3], results[0].Moments.Select(moment => moment.Timestamp.TotalSeconds));
        Assert.Empty(results[1].Moments);
    }

    private static FoundFace Face(TimeSpan? timestamp, double quality) =>
        new(timestamp, new FaceArea(0, 0, 1, 1), quality, [1f, 0f]);
}
