namespace Brollo.Video;

public sealed class FfmpegFrameReader(
    string ffmpegPath, int size, int framesPerSecond = 2, TimeSpan? frameTimeout = null) : IVideoFrameReader
{
    private readonly FfmpegPipe _pipe = new(ffmpegPath, frameTimeout ?? TimeSpan.FromMinutes(1));

    public IEnumerable<VideoFrame> Read(string path, CancellationToken cancellationToken = default)
    {
        string[] arguments =
        [
            .. FfmpegProcess.SafeInput, "-hwaccel", "auto", "-i", $"file:{path}", "-map", "0:V:0",
            "-vf", $"fps={framesPerSecond}:start_time=0,scale={size}:{size}:flags=bilinear",
            "-f", "rawvideo", "-pix_fmt", "rgb24",
        ];
        var frameSize = size * size * 3;
        return _pipe.Read(arguments, frameSize, cancellationToken)
            .Where(pixels => pixels.Length == frameSize)
            .Select((pixels, i) => new VideoFrame(TimeSpan.FromSeconds((double)i / framesPerSecond), pixels));
    }
}
