using System.Diagnostics;

namespace Brollo.Speech;

// Whisper ends its whole process when the graphics card has no memory left, so it does not run in Brollo itself.
public sealed class SpeechProcess : ISpeechRecognizer
{
    private readonly Process _process;
    private volatile string _lastError = "no message";

    public SpeechProcess(string program, IEnumerable<string> arguments)
    {
        _process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        })!;
        _process.ErrorDataReceived += (_, line) =>
        {
            if (!string.IsNullOrWhiteSpace(line.Data))
            {
                _lastError = line.Data;
            }
        };
        _process.BeginErrorReadLine();
    }

    public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken = default)
    {
        using var registration = cancellationToken.Register(_process.Kill);
        try
        {
            SpeechPipe.Write(_process.StandardInput.BaseStream, samples);
            return SpeechPipe.ReadTexts(_process.StandardOutput.BaseStream);
        }
        catch (IOException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _process.WaitForExit();
            throw new SpeechFailedException($"The speech model stopped: {_lastError}", exception);
        }
    }

    public void Dispose()
    {
        _process.Kill();
        _process.WaitForExit();
        _process.Dispose();
    }
}
