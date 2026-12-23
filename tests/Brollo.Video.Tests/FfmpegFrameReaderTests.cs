namespace Brollo.Video.Tests;

public sealed class FfmpegFrameReaderTests : IDisposable
{
    private const int Size = 32;

    private readonly SampleVideo _sample = new();

    private string Video => _sample.Path;

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Frames_have_the_right_time_and_color()
    {
        _sample.Create();

        var frames = new FfmpegFrameReader("ffmpeg", Size).Read(Video, Cancellation).ToArray();

        Assert.Equal([0, 0.5, 1, 1.5, 2, 2.5, 3, 3.5], frames.Select(frame => frame.Timestamp.TotalSeconds));
        Assert.All(frames[..4], frame => Assert.True(frame.Pixels[0] > 200 && frame.Pixels[2] < 50));
        Assert.All(frames[4..], frame => Assert.True(frame.Pixels[0] < 50 && frame.Pixels[2] > 200));
    }

    [Fact]
    public void A_video_is_read_without_the_graphics_card_when_that_fails()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The replacement for FFmpeg is a batch file.");
        _sample.Create();
        var ffmpeg = Path.ChangeExtension(Video, ".cmd");
        File.WriteAllText(ffmpeg, "@echo %* | %SystemRoot%\\System32\\find.exe \"hwaccel\" >nul && exit /b 1\r\n@ffmpeg %*\r\n");

        Assert.Equal(8, new FfmpegFrameReader(ffmpeg, Size).Read(Video, Cancellation).Count());
    }

    [Fact]
    public void A_video_is_read_without_the_graphics_card_when_that_takes_too_long()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The replacement for FFmpeg is a batch file.");
        _sample.Create();
        var ffmpeg = Path.ChangeExtension(Video, ".cmd");
        File.WriteAllText(ffmpeg, "@echo %* | %SystemRoot%\\System32\\find.exe \"hwaccel\" >nul && goto wait\r\n@ffmpeg %*\r\n@exit /b\r\n:wait\r\n@goto wait\r\n");
        var reader = new FfmpegFrameReader(ffmpeg, Size, frameTimeout: TimeSpan.FromSeconds(5));

        Assert.Equal(8, reader.Read(Video, Cancellation).Count());
    }

    [Fact]
    public void Stopping_early_ends_the_process()
    {
        _sample.Create();

        Assert.Single(new FfmpegFrameReader("ffmpeg", Size).Read(Video, Cancellation).Take(1));

        // Windows refuses to delete a file that is still in use.
        File.Delete(Video);
    }

    [Fact]
    public void Cancelling_ends_the_process()
    {
        _sample.Create();
        using var source = new CancellationTokenSource();
        using var frames = new FfmpegFrameReader("ffmpeg", Size).Read(Video, source.Token).GetEnumerator();
        Assert.True(frames.MoveNext());

        source.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => frames.MoveNext());
        File.Delete(Video);
    }

    [Fact]
    public void A_video_that_gives_no_frames_in_time_is_stopped()
    {
        _sample.Create();
        var reader = new FfmpegFrameReader("ffmpeg", Size, frameTimeout: TimeSpan.FromMilliseconds(1));

        Assert.Throws<IOException>(() => reader.Read(Video, Cancellation).ToArray());
        File.Delete(Video);
    }

    [Fact]
    public void A_broken_video_is_reported()
    {
        SampleVideo.SkipWithoutFfmpeg();
        File.WriteAllText(Video, "not a video");

        Assert.Throws<InvalidDataException>(
            () => new FfmpegFrameReader("ffmpeg", Size).Read(Video, Cancellation).ToArray());
    }

    [Fact]
    public void A_playlist_disguised_as_a_video_cannot_open_the_network()
    {
        SampleVideo.SkipWithoutFfmpeg();
        File.WriteAllText(Video, "#EXTM3U\n#EXTINF:1,\nhttp://127.0.0.1:9/video.ts\n#EXT-X-ENDLIST\n");

        Assert.Throws<InvalidDataException>(
            () => new FfmpegFrameReader("ffmpeg", Size).Read(Video, Cancellation).ToArray());
    }

    [Fact]
    public void A_missing_ffmpeg_is_explained()
    {
        var exception = Assert.Throws<FfmpegMissingException>(
            () => new FfmpegFrameReader("no-such-ffmpeg", Size).Read(Video, Cancellation).ToArray());

        Assert.Contains("no-such-ffmpeg", exception.Message);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
}
