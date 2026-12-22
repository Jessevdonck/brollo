namespace Brollo.Api.Thumbnails;

public sealed class UnreadableMediaException(Exception inner)
    : Exception("The original photo or video could not be read.", inner);
