namespace Brollo.Api.Folders;

public interface IFolderPicker
{
    bool IsAvailable { get; }

    // Waits until someone has chosen a folder. Returns null when the window was closed without a choice.
    Task<string?> Pick(string? startFolder);
}
