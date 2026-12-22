using Brollo.Api.Desktop;
using Microsoft.Extensions.Logging;

namespace Brollo.Api.Tests;

public sealed class DesktopTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_log_of_the_previous_start_is_kept()
    {
        var path = Path.Combine(_root, "data", "log.txt");
        Write(path, "first");
        Write(path, "second");
        Write(path, "third");

        Assert.Contains("Warning Test: third", File.ReadAllText(path));
        Assert.Contains("second", File.ReadAllText(Path.Combine(_root, "data", "log.previous.txt")));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(_root, "data")).Length);
    }

    [Fact]
    public async Task A_second_start_waits_until_the_first_one_has_stopped()
    {
        var address = _root.Replace('\\', '/');
        var first = await SingleInstance.Claim(address, () => Task.FromResult(false));
        Assert.NotNull(first);
        Assert.Null(await SingleInstance.Claim(address, () => Task.FromResult(true)));

        var second = SingleInstance.Claim(address, () => Task.FromResult(false));
        Assert.False(second.IsCompleted);
        first.Dispose();
        using var claimed = await second;
        Assert.NotNull(claimed);
    }

    [Fact]
    public void Only_the_files_of_Brollo_are_removed()
    {
        foreach (var name in new[] { "folders.json", "index/a.db", "models/image/b.onnx", "holiday.jpg" })
        {
            var path = Path.Combine(_root, "data", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }

        DataRemover.Remove(Path.Combine(_root, "data"));

        var left = Assert.Single(Directory.GetFileSystemEntries(Path.Combine(_root, "data")));
        Assert.Equal("holiday.jpg", Path.GetFileName(left));
        File.Delete(left);
        DataRemover.Remove(Path.Combine(_root, "data"));
        Assert.False(Directory.Exists(Path.Combine(_root, "data")));
    }

    private static void Write(string path, string message)
    {
        using var log = new LogFile(path);
        log.CreateLogger("Test").LogWarning("{Message}", message);
    }
}
