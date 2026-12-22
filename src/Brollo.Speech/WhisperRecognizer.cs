using System.Runtime.CompilerServices;
using Brollo.Video;
using Whisper.net;

namespace Brollo.Speech;

// Whisper.net uses the GPU through Vulkan and falls back to the CPU by itself.
public sealed class WhisperRecognizer(string modelPath, bool useGpu = true) : ISpeechRecognizer
{
    // Whisper fails on the few samples that can be left at the end of a video. Nobody says a word in 0.1 seconds.
    private const int MinSamples = AudioFormat.SampleRate / 10;

    private readonly WhisperFactory _factory = WhisperFactory.FromPath(
        modelPath, new WhisperFactoryOptions { UseGpu = useGpu });

    public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken = default) =>
        samples.Length < MinSamples
            ? []
            : RecognizeAsync(samples, cancellationToken).ToBlockingEnumerable(CancellationToken.None);

    public void Dispose() => _factory.Dispose();

    private async IAsyncEnumerable<RecognizedText> RecognizeAsync(
        float[] samples, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // DisposeAsync waits until the native code has stopped. Without that, the whole process can crash.
        await using var processor = _factory.CreateBuilder().WithLanguageDetection().WithProbabilities().Build();

        // Also stops the native code when the caller does not read everything.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            await foreach (var segment in processor.ProcessAsync(samples, stop.Token))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new RecognizedText(segment.Start, segment.End, segment.Text.Trim(), segment.Probability);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            await stop.CancelAsync();
        }
    }
}
