using Brollo.Embeddings;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Video;
using ImageMagick;

namespace Brollo.Api.Thumbnails;

public sealed class ThumbnailCreator(IVideoStillReader videos)
{
    private const int Quality = 82;

    public async Task<byte[]?> CreateAsync(
        string path, MediaKind kind, ThumbnailView view, CancellationToken cancellationToken)
    {
        try
        {
            if (kind == MediaKind.Photo)
            {
                return await Task.Run(() => CreateFromPhoto(path, view), cancellationToken);
            }

            var frame = await videos.ReadAsync(path, view.Timestamp, (int)view.Size, cancellationToken);
            return frame is not null && view.Face is { } face ? CropFrame(frame, face) : frame;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException
            or UnauthorizedAccessException or FfmpegMissingException)
        {
            throw new UnreadableMediaException(exception);
        }
    }

    private static byte[] CreateFromPhoto(string path, ThumbnailView view)
    {
        using var stream = File.OpenRead(path);
        return ImageReader.Read(stream, image => CreateFromPhoto(image, view));
    }

    private static byte[] CreateFromPhoto(MagickImage image, ThumbnailView view)
    {
        image.AutoOrient();
        image.ColorSpace = ColorSpace.sRGB;
        image.BackgroundColor = MagickColors.White;
        image.Alpha(AlphaAction.Remove);
        if (view.Face is { } face)
        {
            FaceCropper.Crop(image, face);
        }
        else
        {
            image.Thumbnail(new MagickGeometry((uint)view.Size) { Greater = true });
        }

        image.Quality = Quality;
        return image.ToByteArray(MagickFormat.Jpeg);
    }

    private static byte[] CropFrame(byte[] frame, FaceArea face) =>
        ImageReader.Read(new MemoryStream(frame), image =>
        {
            FaceCropper.Crop(image, face);
            image.Quality = Quality;
            return image.ToByteArray(MagickFormat.Jpeg);
        });
}
