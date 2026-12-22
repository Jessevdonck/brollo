namespace Brollo.Video;

public interface IVideoFrameReader
{
    IEnumerable<VideoFrame> Read(string path, CancellationToken cancellationToken = default);
}
