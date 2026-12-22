using Brollo.Api.Models;

namespace Brollo.Api.Tests;

public sealed class ModelFolderFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    private string DataFolder => Path.Combine(_root, "data");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_models_can_be_in_a_folder_above_the_start()
    {
        var models = CreateFolder("models", "image");
        var start = CreateFolder("src", "app");

        Assert.Equal(models, ModelFolderFinder.Find("models/image", DataFolder, start));
        Assert.Equal(models, ModelFolderFinder.Find(models, DataFolder, start));
    }

    [Fact]
    public void The_data_folder_goes_first()
    {
        CreateFolder("models", "image");
        var models = CreateFolder("data", "models", "image");

        Assert.Equal(models, ModelFolderFinder.Find("models/image", DataFolder, _root));
    }

    [Fact]
    public void Missing_models_belong_in_the_data_folder() =>
        Assert.Equal(
            Path.Combine(DataFolder, "models", "other"), ModelFolderFinder.Find("models/other", DataFolder, _root));

    private string CreateFolder(params string[] names) =>
        Directory.CreateDirectory(Path.Combine([_root, .. names])).FullName;
}
