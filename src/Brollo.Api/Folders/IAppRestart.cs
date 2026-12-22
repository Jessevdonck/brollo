namespace Brollo.Api.Folders;

public interface IAppRestart
{
    // The folder to continue with, or null when the app has to close.
    string? Folder { get; }

    void Request(string folder);
}
