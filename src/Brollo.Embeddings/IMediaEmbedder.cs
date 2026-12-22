namespace Brollo.Embeddings;

public interface IMediaEmbedder
{
    float[][] EmbedImages(float[][] images);

    float[] EmbedText(string text);

    // Frees the memory. The next image loads the model again.
    void UnloadImageModel();
}
