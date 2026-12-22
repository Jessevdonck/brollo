namespace Brollo.Video.Tests;

public sealed class FfmpegAudioReaderTests : IDisposable
{
    private readonly SampleVideo _sample = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Sound_is_read_in_blocks()
    {
        _sample.CreateWithSound(seconds: 5);

        var blocks = new FfmpegAudioReader("ffmpeg", TimeSpan.FromSeconds(2)).Read(_sample.Path, Cancellation).ToArray();

        Assert.Equal([0, 2, 4], blocks.Select(block => block.Start.TotalSeconds));
        Assert.Equal(2 * AudioFormat.SampleRate, blocks[0].Samples.Length);
        Assert.InRange(blocks.Sum(block => block.Samples.Length) / (double)AudioFormat.SampleRate, 4.9, 5.1);
        Assert.InRange(blocks[0].Samples.Max(), 0.05f, 1f);
    }

    [Fact]
    public void Sound_that_starts_later_keeps_its_time()
    {
        _sample.CreateWithSound(seconds: 5, soundDelay: 3);

        var block = Assert.Single(new FfmpegAudioReader("ffmpeg").Read(_sample.Path, Cancellation));

        var firstSound = Array.FindIndex(block.Samples, sample => Math.Abs(sample) > 0.02f);
        Assert.InRange(firstSound / (double)AudioFormat.SampleRate, 2.9, 3.1);
    }

    [Fact]
    public void A_video_without_sound_gives_nothing()
    {
        _sample.Create();

        Assert.Empty(new FfmpegAudioReader("ffmpeg").Read(_sample.Path, Cancellation));
    }

    [Fact]
    public void A_broken_video_is_reported()
    {
        SampleVideo.SkipWithoutFfmpeg();
        File.WriteAllText(_sample.Path, "not a video");

        Assert.Throws<InvalidDataException>(
            () => new FfmpegAudioReader("ffmpeg").Read(_sample.Path, Cancellation).ToArray());
    }
}
