namespace Brollo.Indexing.Texts;

public sealed record TimedText(TimeSpan Start, TimeSpan End, string Text);
