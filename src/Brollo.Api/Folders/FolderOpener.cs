using System.Diagnostics;

namespace Brollo.Api.Folders;

public sealed class FolderOpener : IFolderOpener
{
    public void ShowFile(string path)
    {
        using var process = Process.Start(
            OperatingSystem.IsWindows() ? SelectInExplorer(path)
            : OperatingSystem.IsMacOS() ? new ProcessStartInfo("open", ["-R", path])
            : OpenFolderOf(path));
    }

    // Explorer only understands quotes around the path itself, so this can't be a list of arguments.
    private static ProcessStartInfo SelectInExplorer(string path) =>
        new(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            $"/select,\"{path}\"");

    private static ProcessStartInfo OpenFolderOf(string path) =>
        new(Path.GetDirectoryName(path)!) { UseShellExecute = true };
}
