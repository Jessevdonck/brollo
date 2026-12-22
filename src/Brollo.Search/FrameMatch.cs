using Brollo.Indexing;

namespace Brollo.Search;

public sealed record FrameMatch(IndexedFrame Frame, float Score);
