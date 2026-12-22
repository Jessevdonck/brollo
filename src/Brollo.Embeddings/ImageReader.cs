using ImageMagick;

namespace Brollo.Embeddings;

// Reports every broken image as InvalidDataException, so one file never stops a whole scan.
public static class ImageReader
{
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
}
