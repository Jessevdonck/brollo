namespace Brollo.Video.Tests;

public sealed class FfmpegMetadataReaderTests : IDisposable
{
    private readonly SampleVideo _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Tags_of_a_video_are_read()
    {
        _sample.Create("-metadata", "creation_time=2024-07-01T10:20:30Z", "-metadata", "title=a = b; #1");

        var tags = new FfmpegMetadataReader("ffmpeg").Read(_sample.Path, TestContext.Current.CancellationToken);

        Assert.StartsWith("2024-07-01T10:20:30", tags["creation_time"]);
        Assert.Equal("a = b; #1", tags["title"]);
    }

    [Fact]
    public void Tags_of_chapters_are_left_out()
    {
        var tags = FfmpegMetadataReader.Parse(";FFMETADATA1\ntitle=Two\\\nlines\n[CHAPTER]\ntitle=Intro\n");

        Assert.Equal("Two\nlines", Assert.Single(tags).Value);
    }
}
