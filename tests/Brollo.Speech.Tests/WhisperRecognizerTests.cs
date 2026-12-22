using System.Runtime.CompilerServices;
using Brollo.Video;

namespace Brollo.Speech.Tests;

public sealed class WhisperRecognizerTests
{
    private const string Quote = "ask not what your country can do for you";

    private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Speech_becomes_text()
    {
        using var recognizer = CreateRecognizer();

        AssertRecognizes(recognizer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(40)]
    [InlineData(1600)]
    public void A_very_short_sound_has_no_text(int samples)
    {
        using var recognizer = CreateRecognizer();

        Assert.Empty(recognizer.Recognize(new float[samples], Cancellation));
    }

    [Fact]
    public void The_recognizer_still_works_after_stopping_early()
    {
        using var recognizer = CreateRecognizer();

        Assert.NotEmpty(recognizer.Recognize(ReadSpeech(repeat: 6), Cancellation).First().Text);

        AssertRecognizes(recognizer);
    }

    [Fact]
    public void The_recognizer_still_works_after_cancelling_between_two_parts()
    {
        using var recognizer = CreateRecognizer();
        using var source = new CancellationTokenSource();
        using var parts = recognizer.Recognize(ReadSpeech(repeat: 6), source.Token).GetEnumerator();
        Assert.True(parts.MoveNext());

        source.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => ReadToEnd(parts));
        AssertRecognizes(recognizer);
    }

    [Fact]
    public void The_recognizer_still_works_after_cancelling_during_the_work()
    {
        using var recognizer = CreateRecognizer();
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Assert.ThrowsAny<OperationCanceledException>(
            () => recognizer.Recognize(ReadSpeech(repeat: 6), source.Token).ToArray());
        AssertRecognizes(recognizer);
    }

    private static WhisperRecognizer CreateRecognizer()
    {
        var model = Path.Combine(Root, "models", "whisper-large-v3-turbo", "speech.bin");
        Assert.SkipUnless(File.Exists(model), "The speech model is missing, see README.md.");
        return new WhisperRecognizer(model);
    }

    private static void AssertRecognizes(WhisperRecognizer recognizer)
    {
        var text = string.Join(' ', recognizer.Recognize(ReadSpeech(), Cancellation).Select(part => part.Text));

        Assert.Contains(Quote, text, StringComparison.OrdinalIgnoreCase);
    }

    private static void ReadToEnd(IEnumerator<RecognizedText> parts)
    {
        while (parts.MoveNext())
        {
        }
    }

    // The samples start after a header of 44 bytes.
    private static float[] ReadSpeech(int repeat = 1)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "tests", "reference", "audio", "speech.wav"));
        var samples = bytes[44..].Chunk(2).Select(sample => BitConverter.ToInt16(sample) / 32768f).ToArray();
        Assert.Equal(11, samples.Length / AudioFormat.SampleRate);
        return [.. Enumerable.Repeat(samples, repeat).SelectMany(part => part)];
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
