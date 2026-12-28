using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Tests;

public class LibraryOptionsTests
{
    [Theory]
    [InlineData("photos")]
    [InlineData("photos/")]
    public void The_media_root_ends_with_one_separator(string folder)
    {
        var options = new LibraryOptions { MediaFolder = folder };

        Assert.Equal(Path.GetFullPath("photos") + Path.DirectorySeparatorChar, options.MediaRoot);
    }

    [Theory]
    [InlineData("photos/index.db", false)]
    [InlineData("photos/2024/../sub/index.db", false)]
    [InlineData("photos-index/index.db", true)]
    [InlineData("index.db", true)]
    public void The_index_must_be_outside_the_media_folder(string indexPath, bool expected)
    {
        var options = new LibraryOptions { MediaFolder = "photos", IndexPath = indexPath };

        Assert.Equal(expected, options.IsIndexOutsideMediaFolder);
    }

    [Theory]
    [InlineData("http://127.0.0.1:11434", "qwen3-vl:4b", true)]
    [InlineData("http://localhost:11434", "", true)]
    [InlineData("http://example.com:11434", "qwen3-vl:4b", false)]
    [InlineData("http://192.168.1.5:11434", "qwen3-vl:4b", false)]
    [InlineData("http://127.0.0.1:11434", "qwen3-vl:235b-cloud", false)]
    [InlineData("not an address", "qwen3-vl:4b", false)]
    public void Videos_are_only_described_on_this_computer(string url, string model, bool expected) =>
        Assert.Equal(
            expected, new LibraryOptions { OllamaUrl = url, DescriptionModel = model }.DescribesOnThisComputer);

    [Fact]
    public async Task The_app_does_not_start_with_an_index_inside_the_media_folder()
    {
        using var factory = new ApiFactory();
        // Not through the factory: that one can hide the reason, when the app has stopped before it looks.
        var builder = BrolloApp.CreateBuilder(
        [
            $"--Library:MediaFolder={factory.MediaFolder}",
            $"--Library:IndexPath={Path.Combine(factory.MediaFolder, "index.db")}",
            $"--Library:DataFolder={factory.DataFolder}",
            $"--Library:ModelCatalog={Path.Combine(factory.MediaFolder, "..", "models.json")}",
        ]);
        await using var wrong = BrolloApp.Create(builder, folder: null);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => wrong.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("cannot be inside the media folder", exception.Message);
    }
}
