namespace Brollo.Video;

public static class FrameSampler
{
    public static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(10);

    // Average difference per color value, from 0 to 255.
    private const double MovementThreshold = 12;

    // Keeps a frame when the picture moved, and one every 10 seconds when it did not.
    public static IEnumerable<VideoFrame> Sample(IEnumerable<VideoFrame> frames)
    {
        VideoFrame? last = null;
        foreach (var frame in frames)
        {
            if (last is null
                || frame.Timestamp - last.Timestamp >= LongestGap
                || AverageDifference(frame.Pixels, last.Pixels) >= MovementThreshold)
            {
                last = frame;
                yield return frame;
            }
        }
    }

    private static double AverageDifference(byte[] a, byte[] b)
    {
        long sum = 0;
        for (var i = 0; i < a.Length; i++)
        {
            sum += Math.Abs(a[i] - b[i]);
        }

        return (double)sum / a.Length;
    }
}
