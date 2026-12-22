using System.Numerics.Tensors;

namespace Brollo.Embeddings;

// Some images, such as dark photos and screenshots, match a little with every text. Most of their match with neutral
// texts is taken off the score. Embeddings make that one subtraction.
// Not all of it, because a photo of a forest also matches "a tree" and would then lose its own subject.
public sealed class QueryEmbedder
{
    private const float NeutralShare = 0.75f;

    private readonly IMediaEmbedder _embedder;
    private readonly Lazy<float[]> _neutral;

    public QueryEmbedder(IMediaEmbedder embedder)
    {
        _embedder = embedder;

        // A failure is not kept, so the next search tries again.
        _neutral = new(CreateNeutral, LazyThreadSafetyMode.PublicationOnly);
    }

    public static IReadOnlyList<string> NeutralTexts { get; } =
    [
        "a photo", "a person", "people", "an animal", "a building", "a street", "a tree", "nature", "water", "the sky",
        "food", "a room", "furniture", "a car", "text", "a screenshot", "a drawing", "a dark image", "a blurry image",
        "an object", "a face", "clothes", "a machine", "a sports game", "a plant", "a black and white photo", "night",
        "a crowd", "a road", "a mountain",
    ];

    public float[] Embed(string text)
    {
        var embedding = _embedder.EmbedText(text);
        var result = new float[embedding.Length];
        TensorPrimitives.Subtract(embedding, _neutral.Value, result);
        return result;
    }

    private float[] CreateNeutral()
    {
        var embeddings = NeutralTexts.Select(_embedder.EmbedText).ToArray();
        return [.. Enumerable.Range(0, embeddings[0].Length).Select(i => NeutralShare * embeddings.Average(embedding => embedding[i]))];
    }
}
