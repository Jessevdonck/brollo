namespace Brollo.Descriptions;

public interface IVideoDescriber
{
    // Expects JPEG images from one part of a video, in order. Returns null when the model has no answer.
    string? Describe(IReadOnlyList<byte[]> frames, CancellationToken cancellationToken);

    // Frees the memory of the model.
    void Unload();
}
