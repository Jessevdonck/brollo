using Brollo.Indexing.Media;

namespace Brollo.Indexing.Analyses;

internal sealed record PendingFile(long Id, string Path, MediaKind Kind);
