using Brollo.Video;

namespace Brollo.Speech.Tests;

public sealed class SilenceSkipperTests
{
    [Fact]
    public void Quiet_noise_before_a_sentence_is_skipped()
    {
        var samples = new[] { Sound(3, 0.01f), Sound(2, 0.3f), Sound(1, 0.01f), Sound(1, 0.3f) }
            .SelectMany(part => part).ToArray();

        Assert.Equal(3, FindStart(samples, 0, 7), precision: 1);
        Assert.Equal(4, FindStart(samples, 4, 7), precision: 1);
    }

    [Fact]
    public void Times_outside_the_sound_are_kept()
    {
        Assert.Equal(1, FindStart([], 1, 2));
        Assert.Equal(1, FindStart(Sound(3, 0), 1, 2));
    }

    private static double FindStart(float[] samples, double start, double end) =>
        SilenceSkipper.FindStart(
            samples, new RecognizedText(TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), "words", 1)).TotalSeconds;

    private static float[] Sound(int seconds, float volume) =>
        [.. Enumerable.Range(0, seconds * AudioFormat.SampleRate).Select(i => volume * MathF.Sin(i * 0.2f))];
}
