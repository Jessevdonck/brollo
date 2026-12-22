namespace Brollo.Api.Models;

// The message is shown on the page.
public sealed class DownloadException(string message, Exception? inner = null) : Exception(message, inner);
