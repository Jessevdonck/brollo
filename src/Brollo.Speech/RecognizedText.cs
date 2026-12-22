namespace Brollo.Speech;

public sealed record RecognizedText(TimeSpan Start, TimeSpan End, string Text, float Probability);
