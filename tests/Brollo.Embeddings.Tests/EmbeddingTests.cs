using System.Numerics.Tensors;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings.Tests;

public sealed class EmbeddingFixture
{
    // Lazy: xUnit cannot skip from a fixture constructor.
    private readonly Lazy<float[][]> _photos = new(EmbedPhotos);
    private readonly Lazy<float[][]> _texts = new(EmbedTexts);

    public float[][] Photos => _photos.Value;

    public float[][] Texts => _texts.Value;

    private static float[][] EmbedPhotos()
    {
        using var encoder = new ImageEncoder(Reference.ModelPath("image-encoder.onnx"));
        return encoder.Embed(
            [.. Reference.Instance.Photos.Select(photo => ImagePreprocessor.Prepare(Reference.PhotoPath(photo.File)))]);
    }

    private static float[][] EmbedTexts()
    {
        var tokenizer = new TextTokenizer(Reference.ModelPath("tokenizer.model"));
        using var encoder = new TextEncoder(Reference.ModelPath("text-encoder.onnx"), tokenizer);
        return [.. Reference.Instance.Texts.Select(text => encoder.Embed(text.Text))];
    }
}

public class EmbeddingTests(EmbeddingFixture actual) : IClassFixture<EmbeddingFixture>
{
    private const float MinimumSimilarity = 0.99f;

    // Rounding may swap photos with nearly equal scores.
    private const float TieMargin = 0.002f;

    private static readonly Reference Expected = Reference.Instance;

    [Fact]
    public void Photo_embeddings_match_Python() =>
        AssertSimilar(Expected.Photos.Select(photo => (photo.File, photo.Embedding)), actual.Photos);

    [Fact]
    public void Photo_embeddings_on_the_GPU_match_Python()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "GPU analysis only works on Windows.");
        var images = Expected.Photos.Select(photo => ImagePreprocessor.Prepare(Reference.PhotoPath(photo.File)));

        var embeddings = EmbedOnGpu(Reference.ModelPath("image-encoder.onnx"), [.. images]);

        AssertSimilar(Expected.Photos.Select(photo => (photo.File, photo.Embedding)), embeddings);
    }

    [Fact]
    public void Text_embeddings_match_Python() =>
        AssertSimilar(Expected.Texts.Select(text => (text.Text, text.Embedding)), actual.Texts);

    [Fact]
    public void Every_query_ranks_the_photos_like_Python()
    {
        var largestDifference = 0f;
        for (var i = 0; i < Expected.Texts.Length; i++)
        {
            var text = Expected.Texts[i];
            if (text.BestMatch is null)
            {
                continue;
            }

            var results = Expected.Photos
                .Zip(actual.Photos, (photo, embedding) => (
                    photo.File,
                    Expected: TensorPrimitives.Dot(text.Embedding, photo.Embedding),
                    Actual: TensorPrimitives.Dot(actual.Texts[i], embedding)))
                .OrderByDescending(photo => photo.Actual)
                .ToArray();
            largestDifference = Math.Max(largestDifference, results.Max(r => Math.Abs(r.Expected - r.Actual)));

            Assert.Equal(text.BestMatch, results[0].File.Replace("-rotated", ""));
            foreach (var (higher, lower) in results.Zip(results.Skip(1)))
            {
                Assert.True(
                    higher.Expected >= lower.Expected - TieMargin,
                    $"'{text.Text}': {higher.File} should not rank above {lower.File} "
                    + $"({higher.Expected:F5} and {lower.Expected:F5} in Python)");
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"Largest score difference: {largestDifference:F6}");
    }

    private static float[][] EmbedOnGpu(string modelPath, float[][] images)
    {
        try
        {
            using var encoder = ImageEncoder.CreateOnGpu(modelPath);
            return encoder.Embed(images);
        }
        catch (OnnxRuntimeException exception)
        {
            Assert.Skip("The GPU could not run the model. A model from an older version of the export script must be exported "
                + $"again. {exception.Message}");
            throw;
        }
    }

    private static void AssertSimilar(IEnumerable<(string Name, float[] Embedding)> expected, float[][] actual)
    {
        var similarities = expected
            .Zip(actual, (e, a) => (e.Name, Value: TensorPrimitives.CosineSimilarity(e.Embedding, a)))
            .ToArray();
        TestContext.Current.TestOutputHelper?.WriteLine($"Lowest similarity: {similarities.Min(s => s.Value):F6}");

        Assert.All(similarities, s => Assert.True(s.Value >= MinimumSimilarity, $"'{s.Name}': {s.Value:F4}"));
    }
}
