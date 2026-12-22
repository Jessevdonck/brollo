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
        const string index = "0123456789ABCDEF";
        const string model = "siglip2-base-patch16-224";
        string[] own =
        [
            "folders.json", "log.txt", $"index/{index}.db", $"index/{index}.db-wal", $"index/{index}.v6.backup",
            $"index/{index}.thumbnails/01/a.jpg", $"models/{model}/text-encoder.onnx",
            $"models/{model}/image-encoder.onnx.01234567.part", "models/whisper-large-v3-turbo/speech.bin",
            "models/places/cities1000.txt",
        ];
        string[] others =
        [
            "holiday.jpg", "index/notes.txt", "index/work/plan.db", "models/llama/model.gguf", $"models/{model}/my-notes.txt",
        ];
        var data = Path.Combine(_root, "data");
        foreach (var name in own.Concat(others))
        {
            var path = Path.Combine(data, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
        }

        var models = DataRemover.FindModels(
            new LibraryOptions { ModelFolder = $"models/{model}", ModelCatalog = "models.json" }, data);
        DataRemover.Remove(data, models);

        var left = Directory.GetFiles(data, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(data, path).Replace('\\', '/'));
        Assert.Equal(others.Order(), left.Order());
        Assert.False(Directory.Exists(Path.Combine(data, "models", "places")));

        Directory.Delete(data, recursive: true);
        Directory.CreateDirectory(Path.Combine(data, "index"));
        DataRemover.Remove(data, models);
        Assert.False(Directory.Exists(data));
    }

    private static void Write(string path, string message)
    {
        using var log = new LogFile(path);
        log.CreateLogger("Test").LogWarning("{Message}", message);
    }
}
