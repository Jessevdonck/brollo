using System.Collections.Concurrent;

namespace Brollo.Speech;

// Runs in the process that SpeechProcess starts.
public static class SpeechHost
{
    public const string Argument = "recognize-speech";

    public static void Run(string modelPath, bool useGpu)
    {
        try
        {
            Recognize(modelPath, useGpu);
        }
        catch (Exception exception)
        {
            // Brollo shows the last line.
            Console.Error.WriteLine(exception.Message.ReplaceLineEndings(" "));
            Environment.Exit(1);
        }
    }

    private static void Recognize(string modelPath, bool useGpu)
    {
        var input = Console.OpenStandardInput();
        var output = Console.OpenStandardOutput();
        var blocks = new BlockingCollection<float[]>();

        // Reading on another thread also ends this process during the work, when Brollo is gone.
        new Thread(() =>
        {
            while (SpeechPipe.ReadSamples(input) is { } samples)
            {
                blocks.Add(samples);
            }

            Environment.Exit(0);
        })
        { IsBackground = true }.Start();

        using var recognizer = new WhisperRecognizer(modelPath, useGpu);
        foreach (var samples in blocks.GetConsumingEnumerable())
        {
            SpeechPipe.Write(output, [.. recognizer.Recognize(samples)]);
        }
    }
}
