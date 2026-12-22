using Brollo.Indexing.Media;

namespace Brollo.Search;

public sealed record FrameMatch(IndexedFrame Frame, float Score);
