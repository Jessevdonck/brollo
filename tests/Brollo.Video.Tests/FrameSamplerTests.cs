namespace Brollo.Video.Tests;

public class FrameSamplerTests
{
    [Fact]
    public void A_static_shot_keeps_one_frame_every_ten_seconds()
    {
        var frames = Enumerable.Range(0, 60).Select(i => Frame(i * 0.5, 100));

        Assert.Equal([0, 10, 20], Seconds(frames));
    }

    [Fact]
    public void Every_frame_with_movement_is_kept()
    {
        var frames = Enumerable.Range(0, 5).Select(i => Frame(i * 0.5, (byte)(i * 40)));

        Assert.Equal([0, 0.5, 1, 1.5, 2], Seconds(frames));
    }

    [Fact]
    public void Slow_movement_is_compared_with_the_last_kept_frame()
    {
        var frames = Enumerable.Range(0, 5).Select(i => Frame(i * 0.5, (byte)(i * 6)));

        Assert.Equal([0, 1, 2], Seconds(frames));
    }

    private static IEnumerable<double> Seconds(IEnumerable<VideoFrame> frames) =>
        FrameSampler.Sample(frames).Select(frame => frame.Timestamp.TotalSeconds);

    private static VideoFrame Frame(double seconds, byte color) =>
        new(TimeSpan.FromSeconds(seconds), [color, color, color]);
}
