using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

internal static class EmbeddingSession
{
    private const string OutputName = "unit_embedding";

    public static float[][] Run<T>(
        InferenceSession session,
        string inputName,
        IReadOnlyList<T[]> items,
        ReadOnlySpan<long> itemShape)
        where T : unmanaged
    {
        if (items.Count == 0)
        {
            return [];
        }

        var itemLength = 1;
        foreach (var dimension in itemShape)
        {
            itemLength *= (int)dimension;
        }

        var batch = new T[items.Count * itemLength];
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Length != itemLength)
            {
                throw new ArgumentException($"Item {i} has {items[i].Length} values instead of {itemLength}.", nameof(items));
            }

            items[i].CopyTo(batch, i * itemLength);
        }

        using var input = OrtValue.CreateTensorValueFromMemory(batch, [items.Count, .. itemShape]);
        using var runOptions = new RunOptions();
        using var outputs = session.Run(runOptions, [inputName], [input], [OutputName]);

        var values = outputs[0].GetTensorDataAsSpan<float>();
        var embeddingLength = values.Length / items.Count;
        var embeddings = new float[items.Count][];
        for (var i = 0; i < embeddings.Length; i++)
        {
            embeddings[i] = values.Slice(i * embeddingLength, embeddingLength).ToArray();
        }

        return embeddings;
    }
}
