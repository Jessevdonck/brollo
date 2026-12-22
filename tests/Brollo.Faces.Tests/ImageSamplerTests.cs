namespace Brollo.Faces.Tests;

public class ImageSamplerTests
{
    // Two pixels: black and white.
    private static readonly RgbImage Image = new([0, 0, 0, 200, 200, 200], 2, 1);

    [Fact]
    public void Positions_between_pixels_are_mixed()
    {
        var pixels = ImageSampler.Sample(Image, 1, 1, new Similarity(1, 0, 0.5, 0));

        Assert.Equal([100, 100, 100], pixels);
    }

    [Fact]
    public void Outside_the_image_is_black()
    {
        var pixels = ImageSampler.Sample(Image, 1, 1, new Similarity(1, 0, 50, -50));

        Assert.Equal([0, 0, 0], pixels);
    }

    [Fact]
    public void Making_an_image_smaller_uses_all_pixels()
    {
        // One white pixel in every four.
        var striped = new RgbImage(
            [.. Enumerable.Range(0, 64 * 64).SelectMany(i => Enumerable.Repeat((byte)(i % 4 == 0 ? 200 : 0), 3))], 64, 64);

        var pixels = ImageSampler.Sample(striped, 8, 8, new Similarity(8, 0, 3.5, 3.5));

        Assert.All(pixels, value => Assert.InRange(value, 40, 60));
    }
}
