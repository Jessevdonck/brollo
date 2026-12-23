namespace Brollo.Speech;

// Not an IOException, because that means that only the video can't be read.
public sealed class SpeechFailedException(string message, Exception? innerException = null)
    : Exception(message, innerException);
