using Brollo.Embeddings;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Translation;

public sealed class Translator : ITranslator, IDisposable
{
    // Enough for a search. The decoder reads its whole answer again for every token, so long texts get slow.
    private const int MaxLength = 64;

    private readonly Vocabulary _vocabulary;
    private readonly InferenceSession _encoder;
    private readonly InferenceSession _decoder;
    private readonly long _startId;

    private Translator(string folder)
    {
        _vocabulary = new Vocabulary(GetPath(folder, "source.spm"), GetPath(folder, "vocab.json"));
        _encoder = OnnxModel.Load(GetPath(folder, "encoder.onnx"));
        try
        {
            _decoder = OnnxModel.Load(GetPath(folder, "decoder.onnx"));
            _startId = long.Parse(_decoder.ModelMetadata.CustomMetadataMap["start_id"], null);
        }
        catch
        {
            _encoder.Dispose();
            _decoder?.Dispose();
            throw;
        }
    }

    public static bool CanLoad(string folder) =>
        new[] { "source.spm", "vocab.json", "encoder.onnx", "decoder.onnx" }
            .All(file => File.Exists(GetPath(folder, file)));

    public static Translator Load(string folder) => new(folder);

    public string Translate(string text)
    {
        var source = _vocabulary.Encode(text, MaxLength);
        if (source.Contains(_vocabulary.UnknownId))
        {
            // Not Dutch, such as Japanese. A translation would be a guess.
            return text;
        }

        using var runOptions = new RunOptions();
        using var input = OrtValue.CreateTensorValueFromMemory(source, [1, source.Length]);
        using var encoded = _encoder.Run(runOptions, ["input_ids"], [input], ["encoded"]);

        List<long> output = [_startId];
        while (output.Count < MaxLength)
        {
            var next = GetNext([.. output], encoded[0], runOptions);
            if (next == Vocabulary.EndId)
            {
                break;
            }

            output.Add(next);
        }

        return _vocabulary.Decode(output.Skip(1));
    }

    public void Dispose()
    {
        _encoder.Dispose();
        _decoder.Dispose();
    }

    private long GetNext(long[] output, OrtValue encoded, RunOptions runOptions)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(output, [1, output.Length]);
        using var next = _decoder.Run(runOptions, ["output_ids", "encoded"], [input, encoded], ["next_id"]);
        return next[0].GetTensorDataAsSpan<long>()[0];
    }

    private static string GetPath(string folder, string file) => Path.Combine(folder, file);
}
