using Brollo.Video;

namespace Brollo.Speech;

public sealed class SpeechTranscriber(IAudioReader audioReader, ISpeechRecognizer recognizer)
{
    private static readonly TimeSpan RepeatGap = TimeSpan.FromSeconds(2);

    public IReadOnlyList<SpokenText> Transcribe(string path, CancellationToken cancellationToken = default)
    {
        var spoken = new List<SpokenText>();
        foreach (var block in audioReader.Read(path, cancellationToken))
        {
            foreach (var part in recognizer.Recognize(block.Samples, cancellationToken).Where(SpeechFilter.IsSpeech))
            {
                var start = SilenceSkipper.FindStart(block.Samples, part);
                Add(spoken, new SpokenText(block.Start + start, block.Start + part.End, part.Text));
            }
        }

        return spoken;
    }

    // Whisper sometimes gets stuck and repeats a sentence. Those repeats become one long sentence.
    private static void Add(List<SpokenText> spoken, SpokenText text)
    {
        if (spoken.Count > 0 && spoken[^1] is var last
            && last.Text == text.Text && text.Start - last.End <= RepeatGap)
        {
            spoken[^1] = last with { End = text.End };
        }
        else
        {
            spoken.Add(text);
        }
    }
}
