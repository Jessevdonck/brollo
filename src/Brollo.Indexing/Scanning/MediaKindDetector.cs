using System.Text;
using Brollo.Indexing.Media;

namespace Brollo.Indexing.Scanning;

// Looks at the content, because phones sometimes give a video the name of a photo or the other way around.
internal static class MediaKindDetector
{
    private static readonly string[] PhotoBrands = ["heic", "heix", "heim", "heis", "mif1", "msf1", "avif"];

    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> Png => [0x89, (byte)'P', (byte)'N', (byte)'G'];

    public static MediaKind Detect(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> start = stackalloc byte[12];
            var length = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
            return Detect(start[..length]) ?? MediaScanner.GetKind(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The analysis reports files that can't be opened.
            return MediaScanner.GetKind(path);
        }
    }

    private static MediaKind? Detect(ReadOnlySpan<byte> start)
    {
        if (start.StartsWith(Jpeg) || start.StartsWith(Png))
        {
            return MediaKind.Photo;
        }

        if (start.Length < 12)
        {
            return null;
        }

        if (start[..4].SequenceEqual("RIFF"u8))
        {
            return start[8..].SequenceEqual("WEBP"u8) ? MediaKind.Photo : MediaKind.Video;
        }

        if (!start[4..8].SequenceEqual("ftyp"u8))
        {
            return null;
        }

        return PhotoBrands.Contains(Encoding.ASCII.GetString(start[8..])) ? MediaKind.Photo : MediaKind.Video;
    }
}
