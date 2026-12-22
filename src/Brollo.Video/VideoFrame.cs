namespace Brollo.Video;

// Pixels are RGB bytes, row by row.
public sealed record VideoFrame(TimeSpan Timestamp, byte[] Pixels);
