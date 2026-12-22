using Brollo.Indexing.Scanning;

namespace Brollo.Indexing.Tests;

public class FrameSelectorTests
{
    [Fact]
    public void Frames_with_nearly_the_same_meaning_are_left_out()
    {
        Assert.Equal([0, 2], Select((0, 0), (1, 10), (2, 40), (3, 45)));
    }

    [Fact]
    public void There_is_at_least_one_frame_every_ten_seconds()
    {
        Assert.Equal([0, 10, 20], Select((0, 0), (5, 0), (10, 0), (15, 0), (20, 0)));
    }

    // Every angle stands for a meaning: the further apart, the more two frames differ.
    private static IEnumerable<double> Select(params (int Second, double Angle)[] frames)
    {
        var selector = new FrameSelector();
        foreach (var (second, angle) in frames)
        {
            var (sin, cos) = Math.SinCos(double.DegreesToRadians(angle));
            selector.Add(TimeSpan.FromSeconds(second), [(float)cos, (float)sin]);
        }

        return selector.Selected.Select(frame => frame.Timestamp!.Value.TotalSeconds);
    }
}
