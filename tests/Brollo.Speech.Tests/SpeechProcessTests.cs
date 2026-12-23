namespace Brollo.Speech.Tests;

public sealed class SpeechProcessTests
{
    [Fact]
    public void A_process_that_stops_is_reported_with_its_last_message()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The replacement for the speech model is a Windows command.");
        using var recognizer = new SpeechProcess("cmd.exe", ["/c", "echo out of memory>&2"]);

        var exception = Assert.Throws<SpeechFailedException>(
            () => recognizer.Recognize([1, 2], TestContext.Current.CancellationToken));

        Assert.Equal("The speech model stopped: out of memory", exception.Message);
    }

    [Fact]
    public void Cancelling_ends_the_process()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The replacement for the speech model is a Windows command.");
        using var recognizer = new SpeechProcess("findstr.exe", ["nothing"]);
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Assert.ThrowsAny<OperationCanceledException>(() => recognizer.Recognize([1], source.Token));
    }

    [Fact]
    public void Samples_and_texts_stay_the_same_between_the_processes()
    {
        using var stream = new MemoryStream();
        RecognizedText[] texts = [new(TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(2), "één café", 0.75f)];

        SpeechPipe.Write(stream, [0.5f, -1]);
        SpeechPipe.Write(stream, texts);
        stream.Position = 0;

        Assert.Equal([0.5f, -1], SpeechPipe.ReadSamples(stream)!);
        Assert.Equal(texts, SpeechPipe.ReadTexts(stream));
        Assert.Null(SpeechPipe.ReadSamples(stream));
    }
}
