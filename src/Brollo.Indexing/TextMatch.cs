namespace Brollo.Indexing;

public sealed record TextMatch(long FileId, string Path, MediaKind Kind, TimeSpan Start, string Text);
