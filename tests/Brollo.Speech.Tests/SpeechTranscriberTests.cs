using Brollo.Video;

namespace Brollo.Speech.Tests;

public sealed class SpeechTranscriberTests
{
    [Fact]
    public void Times_count_from_the_start_of_the_video()
    {
        var spoken = Transcribe([Text(1, 3, "hello there")], [Text(2, 4, "see you later")]);

        Assert.Equal(
            [
                new SpokenText(Seconds(1), Seconds(3), "hello there"),
                new SpokenText(Seconds(62), Seconds(64), "see you later"),
            ],
            spoken);
    }

    [Fact]
    public void Repeated_sentences_are_stored_once()
    {
        var spoken = Transcribe([Text(0, 2, "go home now"), Text(2, 4, "go home now"), Text(4, 6, "all right then")]);

        Assert.Equal(
            [
                new SpokenText(Seconds(0), Seconds(4), "go home now"),
                new SpokenText(Seconds(4), Seconds(6), "all right then"),
            ],
            spoken);
    }

    [Fact]
    public void The_same_sentence_later_on_is_another_moment()
    {
        var spoken = Transcribe([Text(10, 11, "come here"), Text(50, 51, "come here")]);

        Assert.Equal([10, 50], spoken.Select(text => text.Start.TotalSeconds));
    }

    [Theory]
    [InlineData("*laughs*", 1, 0.9f)]
    [InlineData("[Music]", 1, 0.9f)]
    [InlineData("", 1, 0.9f)]
    [InlineData("Thank you.", 20, 0.9f)]
    [InlineData("Thank you.", 0.1, 0.9f)]
    [InlineData("and we are all", 1, 0.2f)]
    public void Invented_text_is_left_out(string text, double seconds, float probability) =>
        Assert.Empty(Transcribe([new RecognizedText(TimeSpan.Zero, Seconds(seconds), text, probability)]));

    private static IReadOnlyList<SpokenText> Transcribe(params RecognizedText[][] blocks)
    {
        using var fake = new FakeSpeech(blocks);
        return new SpeechTranscriber(fake, fake).Transcribe("video.mp4", TestContext.Current.CancellationToken);
    }

    private static RecognizedText Text(double start, double end, string text) =>
        new(Seconds(start), Seconds(end), text, 0.9f);

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);

    // Every block of a minute contains its own number as the only sample.
    private sealed class FakeSpeech(RecognizedText[][] blocks) : IAudioReader, ISpeechRecognizer
    {
        public IEnumerable<AudioBlock> Read(string path, CancellationToken cancellationToken) =>
            blocks.Select((_, i) => new AudioBlock(TimeSpan.FromMinutes(i), [i]));

        public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken) =>
            blocks[(int)samples[0]];

        public void Dispose()
        {
        }
    }
}
