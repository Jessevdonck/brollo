using Brollo.Api.Folders;

namespace Brollo.Api.Tests;

public sealed class FolderListTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly FolderList _folders;

    public FolderListTests() => _folders = new FolderList(Path.Combine(_root, "data"));

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_folder_gets_its_own_index_back()
    {
        var first = Open(chosen: null, configured: CreateFolder("a"), indexPath: Path.Combine(_root, "names.db"));
        var second = Open(chosen: CreateFolder("b"), configured: first.MediaFolder, indexPath: first.IndexPath);
        var again = Open(chosen: first.MediaFolder + Path.DirectorySeparatorChar, configured: "", indexPath: "");

        Assert.NotEqual(first.IndexPath, second.IndexPath);
        Assert.Equal(first.IndexPath, again.IndexPath);
        Assert.Equal([first.MediaFolder, second.MediaFolder], _folders.GetAll().Select(known => known.Path));
    }

    [Fact]
    public void The_app_starts_with_the_last_used_folder()
    {
        var folder = CreateFolder("a");
        Open(chosen: folder, configured: "", indexPath: "");

        Assert.Equal(folder, Open(chosen: null, configured: "", indexPath: "").MediaFolder);

        Directory.Delete(folder);
        Assert.False(Open(chosen: null, configured: "", indexPath: "").HasFolder);
    }

    [Fact]
    public void The_folder_in_the_settings_goes_before_the_last_used_folder()
    {
        var configured = CreateFolder("a");
        Open(chosen: CreateFolder("b"), configured: configured, indexPath: "");

        Assert.Equal(configured, Open(chosen: null, configured: configured, indexPath: "").MediaFolder);
    }

    [Fact]
    public void An_index_that_got_another_folder_is_not_used_for_the_old_one()
    {
        var index = Path.Combine(_root, "index.db");
        var old = CreateFolder("a");
        Open(chosen: null, configured: old, indexPath: index);
        Open(chosen: null, configured: CreateFolder("b"), indexPath: index);

        Assert.NotEqual(index, _folders.GetIndexPath(old));
    }

    private string CreateFolder(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    private LibraryOptions Open(string? chosen, string configured, string indexPath)
    {
        var options = new LibraryOptions { MediaFolder = configured, IndexPath = indexPath };
        FolderSelector.Apply(options, _folders, chosen);
        return options;
    }
}
