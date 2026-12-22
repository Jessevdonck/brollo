using Brollo.Api.Thumbnails;
using Brollo.Indexing.Media;
using Brollo.Video;
using ImageMagick;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Tests;

public sealed class ThumbnailCacheTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly LibraryOptions _options;
    private readonly MediaIndex _index;
    private readonly ThumbnailStore _store;
    private readonly ThumbnailCache _cache;

    public ThumbnailCacheTests()
    {
        _options = new LibraryOptions
        {
            MediaFolder = Directory.CreateDirectory(Path.Combine(_root, "media")).FullName,
            IndexPath = Path.Combine(_root, "index.db"),
        };
        _index = new MediaIndex(_options.IndexPath, "test-model");
        _store = new ThumbnailStore(Options.Create(_options));
        _cache = new ThumbnailCache(new ThumbnailCreator(new FfmpegStillReader("ffmpeg")), _store);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Thumbnails_are_kept_next_to_the_index_and_reused()
    {
        var file = Save("a.png", modifiedTicks: 1);

        var first = await ReadThumbnail(file);
        var stored = Assert.Single(StoredThumbnails());
        var written = File.GetLastWriteTimeUtc(stored);

        Assert.Equal(first, await ReadThumbnail(file));
        Assert.Equal(first, File.ReadAllBytes(stored));
        Assert.Equal(written, File.GetLastWriteTimeUtc(stored));
        Assert.Equal(["a.png"], Directory.GetFiles(_options.MediaFolder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Thumbnails_of_changed_and_removed_files_are_deleted()
    {
        await ReadThumbnail(Save("kept.png", modifiedTicks: 1));
        var kept = Assert.Single(StoredThumbnails());
        await ReadThumbnail(Save("changed.png", modifiedTicks: 1));
        await ReadThumbnail(Save("removed.png", modifiedTicks: 1));
        Assert.Equal(3, StoredThumbnails().Length);
        Save("changed.png", modifiedTicks: 2);
        _index.Remove(["removed.png"]);

        _store.RemoveStale(_index);

        Assert.Equal([kept], StoredThumbnails());
    }

    [Fact]
    public async Task A_thumbnail_can_be_deleted_while_it_is_sent()
    {
        var file = Save("a.png", modifiedTicks: 1);
        var expected = await ReadThumbnail(file);
        await using var stream = await GetThumbnail(file);
        _index.Remove(["a.png"]);

        _store.RemoveStale(_index);

        Assert.Empty(StoredThumbnails());
        Assert.Equal(expected, await ReadAll(stream));
    }

    [Fact]
    public async Task A_thumbnail_that_can_not_be_stored_is_still_shown()
    {
        File.WriteAllText(_options.ThumbnailFolder, "a file where the folder should be");

        Assert.NotEmpty(await ReadThumbnail(Save("a.png", modifiedTicks: 1)));
    }

    [Fact]
    public async Task Requests_for_the_same_new_thumbnail_can_run_at_the_same_time()
    {
        for (var round = 0; round < 25; round++)
        {
            var file = Save("a.png", modifiedTicks: round);

            var thumbnails = await Task.WhenAll(
                Enumerable.Range(0, 12).Select(_ => Task.Run(() => ReadThumbnail(file))));

            Assert.All(thumbnails, thumbnail => Assert.Equal(thumbnails[0], thumbnail));
        }

        Assert.Empty(Directory.GetFiles(_options.ThumbnailFolder, "*.tmp", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a photo")]
    public async Task An_unreadable_original_is_reported(string content)
    {
        var file = Save("a.png", modifiedTicks: 1);
        File.WriteAllText(Path.Combine(_options.MediaFolder, "a.png"), content);

        await Assert.ThrowsAsync<UnreadableMediaException>(() => GetThumbnail(file));
    }

    private MediaFile Save(string name, long modifiedTicks)
    {
        using var image = new MagickImage(MagickColors.Red, 20, 20);
        image.Write(Path.Combine(_options.MediaFolder, name));
        var file = new MediaFile(name, MediaKind.Photo, 1, modifiedTicks);
        _index.Save([(file, [new FrameEmbedding(null, [1f, 0f])])]);
        return file;
    }

    private string[] StoredThumbnails() =>
        Directory.GetFiles(_options.ThumbnailFolder, "*.jpg", SearchOption.AllDirectories);

    private async Task<byte[]> ReadThumbnail(MediaFile file)
    {
        await using var stream = await GetThumbnail(file);
        return await ReadAll(stream);
    }

    private static async Task<byte[]> ReadAll(Stream stream)
    {
        using var content = new MemoryStream();
        await stream.CopyToAsync(content, TestContext.Current.CancellationToken);
        return content.ToArray();
    }

    private async Task<Stream> GetThumbnail(MediaFile file)
    {
        var id = _index.GetFrames().Single(frame => frame.Path == file.Path).FileId;
        var path = Path.Combine(_options.MediaFolder, file.Path);
        var thumbnail = await _cache.GetAsync(
            id, file, path, new ThumbnailView(TimeSpan.Zero, ThumbnailSize.Small), TestContext.Current.CancellationToken);
        return Assert.IsType<Stream>(thumbnail, exactMatch: false);
    }
}
