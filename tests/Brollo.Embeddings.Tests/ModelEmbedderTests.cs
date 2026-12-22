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

    [Fact]
    public void A_text_model_that_did_not_load_is_tried_again()
    {
        var folder = Directory.CreateTempSubdirectory("brollo-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "image-encoder.onnx"), "");
            using var embedder = new ModelEmbedder(folder, useGpu: false, NullLogger<ModelEmbedder>.Instance);
            Assert.Throws<FileNotFoundException>(() => embedder.EmbedText("a dog"));

            File.WriteAllText(Path.Combine(folder, "tokenizer.model"), "damaged");

            Assert.IsNotType<FileNotFoundException>(Record.Exception(() => embedder.EmbedText("a dog")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
