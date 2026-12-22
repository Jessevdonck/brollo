using System.Globalization;
using Brollo.Embeddings;
using Brollo.Indexing.Places;
using ImageMagick;

namespace Brollo.Indexing.Details;

internal static class PhotoDetailsReader
{
    public static (DateTime? TakenAt, GeoPosition? Position) Read(string path)
    {
        using var stream = File.OpenRead(path);
        return ImageReader.ReadHeader(stream, Read);
    }

    private static (DateTime? TakenAt, GeoPosition? Position) Read(MagickImage image) =>
        image.GetExifProfile() is { } exif ? (ReadTime(exif), ReadPosition(exif)) : (null, null);

    private static DateTime? ReadTime(IExifProfile exif) =>
        DateTime.TryParseExact(
            exif.GetValue(ExifTag.DateTimeOriginal)?.Value.Trim('\0', ' '),
            "yyyy:MM:dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var time)
            ? time
            : null;

    private static GeoPosition? ReadPosition(IExifProfile exif)
    {
        var latitude = ReadDegrees(exif.GetValue(ExifTag.GPSLatitude)?.Value, exif.GetValue(ExifTag.GPSLatitudeRef)?.Value);
        var longitude = ReadDegrees(
            exif.GetValue(ExifTag.GPSLongitude)?.Value, exif.GetValue(ExifTag.GPSLongitudeRef)?.Value);
        return GeoPosition.Create(latitude, longitude);
    }

    private static double? ReadDegrees(Rational[]? parts, string? direction)
    {
        if (parts is not { Length: 3 })
        {
            return null;
        }

        var degrees = parts[0].ToDouble() + (parts[1].ToDouble() / 60) + (parts[2].ToDouble() / 3600);
        return direction?.TrimStart() is ['S' or 'W', ..] ? -degrees : degrees;
    }
}
