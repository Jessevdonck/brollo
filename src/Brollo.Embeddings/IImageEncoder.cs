namespace Brollo.Embeddings;

public interface IImageEncoder : IDisposable
{
    float[][] Embed(IReadOnlyList<float[]> images);
}
