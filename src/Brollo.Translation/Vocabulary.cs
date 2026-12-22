using System.Text.Json;
using Microsoft.ML.Tokenizers;

namespace Brollo.Translation;

internal sealed class Vocabulary
{
    public const int EndId = 0;

    // SentencePiece writes a space as this character.
    private const char Space = '▁';

    private readonly SentencePieceTokenizer _tokenizer;
    private readonly Dictionary<string, long> _ids;
    private readonly Dictionary<long, string> _pieces;

    public Vocabulary(string tokenizerPath, string vocabularyPath)
    {
        using var tokenizer = File.OpenRead(tokenizerPath);
        _tokenizer = SentencePieceTokenizer.Create(tokenizer, addBeginningOfSentence: false, addEndOfSentence: false);
        using var vocabulary = File.OpenRead(vocabularyPath);
        _ids = JsonSerializer.Deserialize<Dictionary<string, long>>(vocabulary)!;
        _pieces = _ids.ToDictionary(entry => entry.Value, entry => entry.Key);
    }

    public long UnknownId => _ids["<unk>"];

    public long[] Encode(string text, int maxLength)
    {
        var ids = _tokenizer.EncodeToTokens(text, out _)
            .Take(maxLength - 1)
            .Select(token => _ids.GetValueOrDefault(token.Value, UnknownId));
        return [.. ids, EndId];
    }

    public string Decode(IEnumerable<long> ids) =>
        string.Concat(ids.Select(id => _pieces[id])).Replace(Space, ' ').Trim();
}
