namespace Brollo.Faces.Tests;

public class SimilarityTests
{
    [Fact]
    public void Points_that_were_turned_scaled_and_moved_are_found_back()
    {
        var expected = new Similarity(1.2, -0.7, 30, -5);
        FacePoint[] from = [new(0, 0), new(10, 0), new(4, 9), new(-3, 6)];
        FacePoint[] to = [.. from.Select(point => expected.Apply(point.X, point.Y))
            .Select(point => new FacePoint((float)point.X, (float)point.Y))];

        var actual = Similarity.Fit(from, to);

        Assert.Equal(expected.A, actual.A, tolerance: 1e-4);
        Assert.Equal(expected.B, actual.B, tolerance: 1e-4);
        Assert.Equal(expected.X, actual.X, tolerance: 1e-4);
        Assert.Equal(expected.Y, actual.Y, tolerance: 1e-4);
    }

    [Fact]
    public void Points_in_one_place_do_not_break_it()
    {
        var actual = Similarity.Fit([new(5, 5), new(5, 5)], [new(1, 2), new(3, 4)]);

        Assert.Equal((2, 3), actual.Apply(5, 5));
    }
}
