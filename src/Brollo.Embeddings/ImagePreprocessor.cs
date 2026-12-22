using ImageMagick;

namespace Brollo.Embeddings;

public static class ImagePreprocessor
{
    public const int Size = 224;

    public const int ValueCount = 3 * Size * Size;

    public static float[] Prepare(string path)
    {
        using var stream = File.OpenRead(path);
        return Prepare(stream);
    }

    public static float[] Prepare(Stream stream) => ImageReader.Read(stream, Prepare);

    // Expects RGB bytes, row by row, of a picture that already has the right size.
    public static float[] Normalize(byte[] rgb)
    {
        if (rgb.Length != ValueCount)
        {
            throw new ArgumentException($"Expected {ValueCount} values instead of {rgb.Length}.", nameof(rgb));
        }

        var values = new float[ValueCount];
        const int channelSize = Size * Size;
        for (var i = 0; i < channelSize; i++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                values[channel * channelSize + i] = rgb[i * 3 + channel] / 127.5f - 1f;
            }
        }

        return values;
    }

    private static float[] Prepare(MagickImage image)
    {
        image.AutoOrient();
        image.ColorSpace = ColorSpace.sRGB;
        image.HasAlpha = false;

        // Triangle = bilinear, as in Python.
        image.FilterType = FilterType.Triangle;
        image.Resize(new MagickGeometry(Size, Size) { IgnoreAspectRatio = true });

        using var pixels = image.GetPixels();
        var rgb = pixels.ToByteArray(PixelMapping.RGB)
            ?? throw new InvalidDataException("The image has no pixels.");
        return Normalize(rgb);
    }
}
