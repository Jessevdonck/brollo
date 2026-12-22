using Microsoft.Extensions.Logging.Abstractions;

namespace Brollo.Embeddings.Tests;

public class ModelEmbedderTests
{
    [Fact]
    public void The_image_model_loads_again_after_it_was_unloaded()
    {
        var folder = Path.GetDirectoryName(Reference.ModelPath("image-encoder.onnx"))!;
        using var embedder = new ModelEmbedder(folder, useGpu: false, NullLogger<ModelEmbedder>.Instance);
        var photo = Reference.PhotoPath(Reference.Instance.Photos[0].File);
        float[][] images = [ImagePreprocessor.Prepare(photo)];

        var before = embedder.EmbedImages(images);
        embedder.UnloadImageModel();
        embedder.UnloadImageModel();

        Assert.Equal(before, embedder.EmbedImages(images));
    }
}
