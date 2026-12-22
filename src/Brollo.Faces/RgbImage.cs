using Brollo.Embeddings;
using ImageMagick;

namespace Brollo.Faces;

// Three bytes for every pixel, row by row.
public sealed record RgbImage(byte[] Pixels, int Width, int Height)
{
    // Larger photos take more memory and do not give better results.
    private const uint MaxSize = 2048;

    public static RgbImage Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static RgbImage Load(Stream stream) => ImageReader.Read(stream, Read);

    public RgbImage Resize(int width, int height)
    {
        var settings = new PixelReadSettings((uint)Width, (uint)Height, StorageType.Char, PixelMapping.RGB);
        using var image = new MagickImage();
        image.ReadPixels(Pixels, settings);
        image.FilterType = FilterType.Triangle;
        image.Resize(new MagickGeometry((uint)width, (uint)height) { IgnoreAspectRatio = true });
        using var pixels = image.GetPixels();
        return new RgbImage(pixels.ToByteArray(PixelMapping.RGB)!, width, height);
    }

    private static RgbImage Read(MagickImage image)
    {
        image.AutoOrient();
        image.ColorSpace = ColorSpace.sRGB;
        image.HasAlpha = false;
        image.Resize(new MagickGeometry(MaxSize, MaxSize) { Greater = true });

        using var pixels = image.GetPixels();
        var rgb = pixels.ToByteArray(PixelMapping.RGB)
            ?? throw new InvalidDataException("The image has no pixels.");
        return new RgbImage(rgb, (int)image.Width, (int)image.Height);
    }
}
