using Brollo.Indexing.Analyses;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Video;
using ImageMagick;

namespace Brollo.Indexing.Tests;

public sealed class DetailsAnalysisTests : IDisposable, IVideoMetadataReader
{
    private static readonly DateTime Modified = new(2025, 3, 4, 5, 6, 7);

    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly DetailsIndex _details;

    public DetailsAnalysisTests()
    {
        _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _details = new DetailsIndex(_index);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_photo_uses_its_own_date_and_place()
    {
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.DateTimeOriginal, "2024:07:01 23:59:59");
        exif.SetValue(ExifTag.GPSLatitude, [new Rational(22), new Rational(57), new Rational(0)]);
        exif.SetValue(ExifTag.GPSLatitudeRef, "S");
        exif.SetValue(ExifTag.GPSLongitude, [new Rational(43), new Rational(12), new Rational(36)]);
        exif.SetValue(ExifTag.GPSLongitudeRef, "W");
        var id = AddPhoto("a.jpg", exif);

        Run();

        var details = _details.Find(id)!;
        Assert.Equal(new DateTime(2024, 7, 1, 23, 59, 59), details.TakenAt);
        Assert.Equal(-22.95, details.Position!.Latitude, precision: 6);
        Assert.Equal(-43.21, details.Position.Longitude, precision: 6);
    }

    [Theory]
    [InlineData("0000:00:00 00:00:00")]
    [InlineData(null)]
    public void Without_a_date_the_file_itself_decides(string? date)
    {
        var exif = new ExifProfile();
        if (date is not null)
        {
            exif.SetValue(ExifTag.DateTimeOriginal, date);
        }

        var id = AddPhoto("a.jpg", exif);

        Run();

        Assert.Equal(new MediaDetails(Modified, null, HasOwnDate: false), _details.Find(id));
    }

    [Fact]
    public void An_empty_photo_does_not_stop_the_others()
    {
        var empty = AddPhoto("a.jpg", new ExifProfile());
        var good = AddPhoto("b.jpg", new ExifProfile());
        File.WriteAllText(Path.Combine(_root, "a.jpg"), "");

        Assert.Equal("a.jpg", Assert.Single(Analyze()).Path);

        Assert.Null(_details.Find(empty));
        Assert.NotNull(_details.Find(good));
    }

    [Fact]
    public void A_video_uses_its_tags()
    {
        File.WriteAllText(Path.Combine(_root, "a.mp4"), "");
        var id = Save("a.mp4", MediaKind.Video);

        Run();

        Assert.Equal(new DateTime(2024, 7, 2, 7, 30, 0), _details.Find(id)!.TakenAt);
    }

    [Fact]
    public void A_period_includes_its_first_and_last_day()
    {
        var first = Save("a.jpg", MediaKind.Photo);
        var last = Save("b.jpg", MediaKind.Photo);
        var later = Save("c.jpg", MediaKind.Photo);
        _details.Save(first, new MediaDetails(new DateTime(2024, 7, 1), null));
        _details.Save(last, new MediaDetails(new DateTime(2024, 7, 31, 23, 59, 59), null));
        _details.Save(later, new MediaDetails(new DateTime(2024, 8, 1), null));

        Assert.Equal([first, last], _details.GetFilesBetween(new(2024, 7, 1), new(2024, 7, 31)).Order());
        Assert.Equal([later], _details.GetFilesBetween(new(2024, 8, 1), null));
        Assert.Equal([first], _details.GetFilesBetween(null, new(2024, 7, 1)));
        Assert.Equal(
            ["c.jpg", "b.jpg"],
            _index.GetNewestFiles(new HashSet<long> { first, last, later }, 2).Select(entry => entry.File.Path));
    }

    public IReadOnlyDictionary<string, string> Read(string path, CancellationToken cancellationToken) =>
        new Dictionary<string, string> { ["com.apple.quicktime.creationdate"] = "2024-07-02T07:30:00+0900" };

    private long AddPhoto(string name, ExifProfile exif)
    {
        using var image = new MagickImage(MagickColors.Red, 8, 8);
        image.SetProfile(exif);
        image.Write(Path.Combine(_root, name));
        File.SetLastWriteTime(Path.Combine(_root, name), Modified);
        return Save(name, MediaKind.Photo);
    }

    private long Save(string name, MediaKind kind)
    {
        _index.Save([(new MediaFile(name, kind, 1, 1), [new FrameEmbedding(null, [1f, 0f])])]);
        return _index.GetFrames().Single(frame => frame.Path == name).FileId;
    }

    private void Run() => Assert.Empty(Analyze());

    private IReadOnlyList<SkippedFile> Analyze() => new AnalysisRunner(_index).Run(
        new DetailsAnalysis(_details, this, places: null), _root, cancellationToken: TestContext.Current.CancellationToken);
}
