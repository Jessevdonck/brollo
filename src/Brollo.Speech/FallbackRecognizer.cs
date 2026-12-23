namespace Brollo.Speech;

// Continues on the CPU when the graphics card fails, and tries the card again later, because the CPU is much slower.
public sealed class FallbackRecognizer(
    Func<bool, ISpeechRecognizer> create, bool useGpu, Action<string> onFallback, TimeProvider clock) : ISpeechRecognizer
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);

    private ISpeechRecognizer? _recognizer;
    private bool _isOnGpu;
    private DateTimeOffset _retryAt;

    public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken = default)
    {
        var onGpu = useGpu && clock.GetUtcNow() >= _retryAt;
        try
        {
            return Recognize(samples, onGpu, cancellationToken);
        }
        catch (SpeechFailedException exception) when (onGpu)
        {
            onFallback(exception.Message);
            _retryAt = clock.GetUtcNow() + RetryDelay;
            return Recognize(samples, onGpu: false, cancellationToken);
        }
    }

    public void Dispose()
    {
        _recognizer?.Dispose();
        _recognizer = null;
    }

    private RecognizedText[] Recognize(float[] samples, bool onGpu, CancellationToken cancellationToken)
    {
        if (_isOnGpu != onGpu)
        {
            Dispose();
            _isOnGpu = onGpu;
        }

        _recognizer ??= create(onGpu);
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
