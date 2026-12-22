using Brollo.Indexing.Media;

namespace Brollo.Indexing.Tests;

public sealed class FileIdTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;

    public FileIdTests() => _index = new MediaIndex(Path.Combine(_root, "media.db"), "test-model");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_changed_file_keeps_its_id()
    {
        Save("a.jpg", size: 1);
        Save("b.jpg", size: 1);
        var id = IdOf("a.jpg");

        Save("a.jpg", size: 2);

        Assert.Equal(id, IdOf("a.jpg"));
        Assert.Equal(2, _index.GetFiles().Single(file => file.Path == "a.jpg").Size);
    }

    [Fact]
    public void The_id_of_a_removed_file_is_not_used_again()
    {
        Save("a.jpg", size: 1);
        Save("b.jpg", size: 1);
        var id = IdOf("b.jpg");
        _index.Remove(["b.jpg"]);

        Save("c.jpg", size: 1);

        Assert.NotEqual(id, IdOf("c.jpg"));
    }

    private void Save(string path, long size) =>
        _index.Save([(new MediaFile(path, MediaKind.Photo, size, 1), [new FrameEmbedding(null, [1f, 0f])])]);

    private long IdOf(string path) => _index.GetFrames().Single(frame => frame.Path == path).FileId;
}
