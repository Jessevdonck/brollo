namespace Brollo.Speech;

// Whisper invents text for music, noise and silence. These checks remove most of it.
internal static class SpeechFilter
{
    private const float MinProbability = 0.4f;

    // People say about 5 (Chinese) to 20 (fast English) characters per second.
    private const double MinCharactersPerSecond = 1;
    private const double MaxCharactersPerSecond = 40;

    public static bool IsSpeech(RecognizedText text) =>
        text.Probability >= MinProbability && !IsSoundDescription(text.Text) && HasNormalSpeed(text);

    // Such as "*laughs*", "[Music]" and "(applause)".
    private static bool IsSoundDescription(string text) =>
        text.Length == 0 || (text[0], text[^1]) is ('*', '*') or ('[', ']') or ('(', ')') or ('♪', '♪');

    private static bool HasNormalSpeed(RecognizedText text)
    {
        var speed = text.Text.Length / (text.End - text.Start).TotalSeconds;
        return speed is >= MinCharactersPerSecond and <= MaxCharactersPerSecond;
    }
}
