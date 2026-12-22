namespace Brollo.Video;

public interface IAudioReader
{
    // Gives nothing for a video without sound.
    IEnumerable<AudioBlock> Read(string path, CancellationToken cancellationToken = default);
}
