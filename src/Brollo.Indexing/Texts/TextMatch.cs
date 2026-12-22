using Brollo.Indexing.Media;

namespace Brollo.Indexing.Texts;

public sealed record TextMatch(long FileId, string Path, MediaKind Kind, TimeSpan Start, string Text);
