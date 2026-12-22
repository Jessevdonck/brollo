namespace Brollo.Search;

// The matching frames of one file, best first.
public sealed record FileMatches(IReadOnlyList<FrameMatch> Frames)
{
    public FrameMatch Best => Frames[0];
}
