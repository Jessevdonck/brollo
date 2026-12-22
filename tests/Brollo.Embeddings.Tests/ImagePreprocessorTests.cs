using ImageMagick;

namespace Brollo.Embeddings.Tests;

public class ImagePreprocessorTests
{
    public static TheoryData<string> Photos => [.. Reference.Instance.Photos.Select(photo => photo.File)];

    [Theory]
    [MemberData(nameof(Photos))]
    public void Pixels_are_nearly_equal_to_Python(string file)
    {
        var actual = ImagePreprocessor.Prepare(Reference.PhotoPath(file));
        var expected = ReadReferencePixels(file);

        Assert.Equal(expected.Length, actual.Length);
        var differences = actual.Zip(expected, (a, e) => Math.Abs(a - e) * 127.5).ToArray();
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"{file}: average {differences.Average():F3}, largest {differences.Max():F1} of 255");

        Assert.True(differences.Average() < 0.5, $"Average difference {differences.Average():F3}");
        Assert.True(differences.Max() < 2.5, $"Largest difference {differences.Max():F1}");
    }

    [Fact]
    public void Transparency_is_ignored()
    {
        using var image = new MagickImage(new MagickColor(255, 0, 0, 100), 40, 30);

        var values = Prepare(image, MagickFormat.Png);

        AssertColor(values, 1f, -1f, -1f);
    }

    [Fact]
    public void Grayscale_photos_fill_all_channels()
    {
        using var image = new MagickImage(new MagickColor(200, 200, 200), 40, 30);
        image.ColorSpace = ColorSpace.Gray;

        var values = Prepare(image, MagickFormat.Jpeg);

        const float gray = 200 / 127.5f - 1f;
        AssertColor(values, gray, gray, gray);
    }

    private static float[] Prepare(MagickImage image, MagickFormat format)
    {
        using var stream = new MemoryStream(image.ToByteArray(format));
        return ImagePreprocessor.Prepare(stream);
    }

    private static void AssertColor(float[] values, params float[] color)
    {
        var channels = values.Chunk(values.Length / 3).ToArray();
        for (var i = 0; i < 3; i++)
        {
            Assert.All(channels[i], value => Assert.Equal(color[i], value, 0.01f));
        }
    }

    private static float[] ReadReferencePixels(string file)
    {
        using var image = new MagickImage(Reference.PixelsPath(file));
        using var pixels = image.GetPixels();
        var rgb = pixels.ToByteArray(PixelMapping.RGB)!;
        var size = rgb.Length / 3;
        return [.. Enumerable.Range(0, rgb.Length).Select(i => rgb[i % size * 3 + i / size] / 127.5f - 1f)];
    }
}
