using System.Runtime.CompilerServices;
using Brollo.Speech;

namespace Brollo.Api.Tests;

public sealed class SpeechHostTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));

    [Fact]
    public void Another_process_turns_speech_into_text()
    {
        var model = Path.Combine(Root, "models", "whisper-large-v3-turbo", "speech.bin");
        Assert.SkipUnless(File.Exists(model), "The speech model is missing, see docs/optional-features.md.");
        var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Brollo.Api.exe" : "Brollo.Api");
        using var recognizer = new SpeechProcess(program, [SpeechHost.Argument, model, "true"]);
        var samples = ReadSpeech();

        for (var i = 0; i < 2; i++)
        {
            var parts = recognizer.Recognize(samples, TestContext.Current.CancellationToken);
            Assert.Contains(
                "ask not what your country can do for you",
                string.Join(' ', parts.Select(part => part.Text)),
                StringComparison.OrdinalIgnoreCase);
        }
    }

    // The samples start after a header of 44 bytes.
    private static float[] ReadSpeech()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "tests", "reference", "audio", "speech.wav"));
        return [.. bytes[44..].Chunk(2).Select(sample => BitConverter.ToInt16(sample) / 32768f)];
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
