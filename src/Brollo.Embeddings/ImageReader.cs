using ImageMagick;

namespace Brollo.Embeddings;

// Reports every broken image as InvalidDataException, so one file never stops a whole scan.
public static class ImageReader
{
    // A drawing such as SVG can name other files, also on another computer, and gets them while it is read.
    private static readonly HashSet<MagickFormat> PhotoFormats =
    [
        MagickFormat.Jpeg, MagickFormat.Png, MagickFormat.WebP, MagickFormat.Heic, MagickFormat.Avif, MagickFormat.Gif,
        MagickFormat.Bmp, MagickFormat.Tiff, MagickFormat.Jxl, MagickFormat.Jp2, MagickFormat.Psd,
    ];

    public static T Read<T>(Stream stream, Func<MagickImage, T> use) =>
        Use(stream, image => image.Read(stream), use);

    // Much faster, but the image has no pixels.
    public static T ReadHeader<T>(Stream stream, Func<MagickImage, T> use) =>
        Use(stream, image => image.Ping(stream), use);

    private static T Use<T>(Stream stream, Action<MagickImage> load, Func<MagickImage, T> use)
    {
        // Magick.NET sees this as a mistake in the code instead of a broken image.
        if (stream.Length == 0)
        {
            throw new InvalidDataException("The file is empty.");
        }

        if (!IsPhoto(stream))
        {
            throw new InvalidDataException("The file is not a photo.");
        }

        try
        {
            using var image = new MagickImage();
            load(image);
            return use(image);
        }
        catch (MagickException exception) when (exception
            is MagickResourceLimitErrorException or MagickCacheErrorException)
        {
            // Not enough memory or disk space, so the image itself can still be fine.
            throw new IOException(exception.Message, exception);
        }
        catch (MagickException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    private static bool IsPhoto(Stream stream)
    {
        var start = new byte[64];
        var length = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        return MagickFormatInfo.Create(start[..length]) is { } info && PhotoFormats.Contains(info.Format);
    }
}
