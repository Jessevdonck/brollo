using Brollo.Indexing.People;
using ImageMagick;

namespace Brollo.Api.Thumbnails;

internal static class FaceCropper
{
    // Shows some hair and shoulders around the face.
    private const double Margin = 1.7;

    private const uint MaxSize = 240;

    // Cuts out a square that stays inside the image.
    public static void Crop(MagickImage image, FaceArea face)
    {
        double width = image.Width, height = image.Height;
        var size = Math.Min(
            Math.Max(face.Width * width, face.Height * height) * Margin, Math.Min(width, height));
        var x = Math.Clamp(((face.X + (face.Width / 2)) * width) - (size / 2), 0, width - size);
        var y = Math.Clamp(((face.Y + (face.Height / 2)) * height) - (size / 2), 0, height - size);

        image.Crop(new MagickGeometry((int)x, (int)y, (uint)Math.Max(1, size), (uint)Math.Max(1, size)));
        image.ResetPage();
        image.Thumbnail(new MagickGeometry(MaxSize) { Greater = true });
    }
}
