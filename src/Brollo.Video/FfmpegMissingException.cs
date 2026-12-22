namespace Brollo.Video;

public sealed class FfmpegMissingException(string ffmpegPath, Exception inner) : Exception(
    $"FFmpeg could not be started from '{ffmpegPath}'. Install it to use videos.", inner);
