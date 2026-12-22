using Brollo.Video;

namespace Brollo.Speech;

// Whisper often counts the silence before a sentence as a part of it, so a video would open too early.
internal static class SilenceSkipper
{
    private const int WindowSize = AudioFormat.SampleRate / 10;

    // Compared to the loudest part of the sentence, so quiet background noise also counts as silence.
    private const float SilenceLevel = 0.1f;

    public static TimeSpan FindStart(float[] samples, RecognizedText text)
    {
        var first = Math.Clamp((int)(text.Start.TotalSeconds * AudioFormat.SampleRate), 0, samples.Length);
        var last = Math.Clamp((int)(text.End.TotalSeconds * AudioFormat.SampleRate), first, samples.Length);
        var loudness = samples[first..last].Chunk(WindowSize).Select(Loudness).ToArray();
        if (loudness.Length == 0)
        {
            return text.Start;
        }

        var limit = loudness.Max() * SilenceLevel;
        var silent = loudness.TakeWhile(value => value < limit).Count();
        return text.Start + TimeSpan.FromSeconds((double)silent * WindowSize / AudioFormat.SampleRate);
    }

    private static float Loudness(float[] window) => MathF.Sqrt(window.Sum(sample => sample * sample));
}
