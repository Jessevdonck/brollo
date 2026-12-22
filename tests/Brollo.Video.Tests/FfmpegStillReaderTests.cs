namespace Brollo.Video.Tests;

public sealed class FfmpegStillReaderTests : IDisposable
{
    private readonly SampleVideo _sample = new();
    private readonly FfmpegStillReader _reader = new("ffmpeg");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _sample.Dispose();

    [Fact]
    public async Task A_still_is_a_jpeg_and_differs_by_time()
    {
        _sample.Create();

        var red = await _reader.ReadAsync(_sample.Path, TimeSpan.FromSeconds(0.5), 480, Cancellation);
        var blue = await _reader.ReadAsync(_sample.Path, TimeSpan.FromSeconds(3), 480, Cancellation);

        Assert.Equal([0xFF, 0xD8], red![..2]);
        Assert.NotEqual(red, blue);
    }

    [Fact]
    public async Task There_is_no_still_after_the_end()
    {
        _sample.Create();

        Assert.Null(await _reader.ReadAsync(_sample.Path, TimeSpan.FromMinutes(1), 480, Cancellation));
    }
}
