namespace Brollo.Indexing;

public sealed record TimedText(TimeSpan Start, TimeSpan End, string Text);
