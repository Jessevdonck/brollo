namespace Brollo.Video;

public interface IVideoMetadataReader
{
    // Returns the tags of the whole file, such as creation_time.
    IReadOnlyDictionary<string, string> Read(string path, CancellationToken cancellationToken);
}
