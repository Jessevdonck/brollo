using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Speech;
using Brollo.Video;

namespace Brollo.Indexing.Texts;

public sealed class SpeechAnalysis(
    SpeechIndex index, IAudioReader audioReader, string model, Func<ISpeechRecognizer> createRecognizer) : IMediaAnalysis
{
    private ISpeechRecognizer? _recognizer;

    public string Name => "speech";

    public string Model => model;

    public bool Supports(MediaKind kind) => kind == MediaKind.Video;

    public void Analyze(long fileId, string path, CancellationToken cancellationToken)
    {
        _recognizer ??= createRecognizer();
        var spoken = new SpeechTranscriber(audioReader, _recognizer).Transcribe(path, cancellationToken);
        index.Save(fileId, spoken.Select(text => new TimedText(text.Start, text.End, text.Text)));
    }

    public void Complete(CancellationToken cancellationToken)
    {
    }

    public void Unload()
    {
        _recognizer?.Dispose();
        _recognizer = null;
    }
}
