namespace Brollo.Speech;

// Continues on the CPU when the graphics card fails.
public sealed class FallbackRecognizer(Func<bool, ISpeechRecognizer> create, bool useGpu, Action<string> onFallback)
    : ISpeechRecognizer
{
    private ISpeechRecognizer? _recognizer;
    private bool _useGpu = useGpu;

    public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken = default)
    {
        try
        {
            return RecognizeOnce(samples, cancellationToken);
        }
        catch (IOException exception) when (_useGpu)
        {
            onFallback(exception.Message);
            _useGpu = false;
            return RecognizeOnce(samples, cancellationToken);
        }
    }

    public void Dispose()
    {
        _recognizer?.Dispose();
        _recognizer = null;
    }

    private RecognizedText[] RecognizeOnce(float[] samples, CancellationToken cancellationToken)
    {
        _recognizer ??= create(_useGpu);
        try
        {
            return [.. _recognizer.Recognize(samples, cancellationToken)];
        }
        catch
        {
            // Its process has stopped, so the next call needs a new one.
            Dispose();
            throw;
        }
    }
}
