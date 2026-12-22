namespace Brollo.Descriptions;

public sealed class DescriberUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
