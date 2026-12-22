namespace Brollo.Speech;

public interface ISpeechRecognizer : IDisposable
{
    IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken = default);
}
