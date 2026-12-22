namespace Brollo.Video;

public interface IVideoStillReader
{
    // Returns a JPEG that fits in a square of the given size, or null when the video has no frame at that time.
    Task<byte[]?> ReadAsync(string path, TimeSpan timestamp, int maxSize, CancellationToken cancellationToken);
}
