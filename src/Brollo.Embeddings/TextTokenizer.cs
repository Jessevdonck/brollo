using Microsoft.ML.Tokenizers;

namespace Brollo.Embeddings;

public sealed class TextTokenizer
{
    public const int Length = 64;

    private const int PadId = 0;
    private const int EndOfSequenceId = 1;

    private readonly LlamaTokenizer _tokenizer;

    public TextTokenizer(string modelPath)
    {
        using var stream = File.OpenRead(modelPath);
        _tokenizer = LlamaTokenizer.Create(stream, addBeginOfSentence: false, addEndOfSentence: false);
    }

    public long[] Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var ids = _tokenizer.EncodeToIds(text.ToLowerInvariant());
        var count = Math.Min(ids.Count, Length - 1);

        var result = new long[Length];
        Array.Fill(result, PadId);
        for (var i = 0; i < count; i++)
        {
            result[i] = ids[i];
        }

        result[count] = EndOfSequenceId;
        return result;
    }
}
