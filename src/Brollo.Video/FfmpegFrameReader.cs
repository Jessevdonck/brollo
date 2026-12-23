namespace Brollo.Video;

public sealed class FfmpegFrameReader(
    string ffmpegPath, int size, int framesPerSecond = 2, TimeSpan? frameTimeout = null) : IVideoFrameReader
{
    private readonly FfmpegPipe _pipe = new(ffmpegPath, frameTimeout ?? TimeSpan.FromMinutes(1));

    public IEnumerable<VideoFrame> Read(string path, CancellationToken cancellationToken = default)
    {
        var frameSize = size * size * 3;
        return ReadPixels(path, frameSize, cancellationToken)
            .Where(pixels => pixels.Length == frameSize)
            .Select((pixels, i) => new VideoFrame(TimeSpan.FromSeconds((double)i / framesPerSecond), pixels));
    }

    // Without a working graphics card, such as in some virtual machines, FFmpeg can crash instead of using the CPU.
    // Windows can keep it open for a while after that, for an error report.
    private IEnumerable<byte[]> ReadPixels(string path, int frameSize, CancellationToken cancellationToken)
    {
        var frames = ReadPixels(path, frameSize, ["-hwaccel", "auto"], cancellationToken).GetEnumerator();
        bool hasFrame;
        try
        {
            hasFrame = frames.MoveNext();
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            frames = ReadPixels(path, frameSize, [], cancellationToken).GetEnumerator();
            hasFrame = frames.MoveNext();
        }

        using (frames)
        {
            for (; hasFrame; hasFrame = frames.MoveNext())
            {
                yield return frames.Current;
            }
        }
    }

    private IEnumerable<byte[]> ReadPixels(
        string path, int frameSize, string[] decoder, CancellationToken cancellationToken)
    {
        string[] arguments =
        [
            .. FfmpegProcess.SafeInput, .. decoder, "-i", $"file:{path}", "-map", "0:V:0",
            "-vf", $"fps={framesPerSecond}:start_time=0,scale={size}:{size}:flags=bilinear",
            "-f", "rawvideo", "-pix_fmt", "rgb24",
        ];
        return _pipe.Read(arguments, frameSize, cancellationToken);
    }
}
