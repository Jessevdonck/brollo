namespace Brollo.Indexing.Texts;

// A part of a video, with the times of the frames that show it best.
internal sealed record VideoSegment(IReadOnlyList<TimeSpan> Frames)
{
    // A model gets confused by a long video, and a search should open a video at the right part.
    private static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(2);

    private const int MaxFrames = 5;

    public TimeSpan Start => Frames[0];

    public TimeSpan End => Frames[^1];

    public static IReadOnlyList<VideoSegment> Split(IEnumerable<TimeSpan> frames) =>
        [.. frames
            .GroupBy(time => time.Ticks / MaxLength.Ticks)
            .Select(part => new VideoSegment(SpreadOut([.. part])))];

    // Always keeps the first and the last frame.
    private static IReadOnlyList<TimeSpan> SpreadOut(TimeSpan[] frames) =>
        frames.Length <= MaxFrames
            ? frames
            : [.. Enumerable.Range(0, MaxFrames).Select(i => frames[i * (frames.Length - 1) / (MaxFrames - 1)])];
}
