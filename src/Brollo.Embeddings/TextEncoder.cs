using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

public sealed class TextEncoder : IDisposable
{
    private readonly InferenceSession _session;
    private readonly TextTokenizer _tokenizer;

    public TextEncoder(string modelPath, TextTokenizer tokenizer, SessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tokenizer);
        _tokenizer = tokenizer;
        _session = OnnxModel.Load(modelPath, options);
    }

    public float[] Embed(string text) =>
        EmbeddingSession.Run(_session, "input_ids", [_tokenizer.Encode(text)], [TextTokenizer.Length])[0];

    public void Dispose() => _session.Dispose();
}
