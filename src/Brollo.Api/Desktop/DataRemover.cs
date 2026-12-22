using System.Text.RegularExpressions;
using Brollo.Api.Models;

namespace Brollo.Api.Desktop;

public static partial class DataRemover
{
    public static void AskAndRemove(LibraryOptions options)
    {
        const string question =
            "Do you also want to delete the search index, the names you gave to people and the downloaded models?\n\n"
            + "Your photos and videos are not touched. Choose No if you want to install Brollo again.";
        var dataFolder = options.ResolvedDataFolder;
        if (Directory.Exists(dataFolder) && DesktopApp.Ask(question))
        {
            Remove(dataFolder, FindModels(options, dataFolder));
        }
    }

    // Models in another folder are not from Brollo, so this only looks in the data folder.
    public static ModelCatalog FindModels(LibraryOptions options, string dataFolder) =>
        ModelCatalog.Load(
            Path.GetFullPath(options.ModelCatalog, AppContext.BaseDirectory),
            new LibraryOptions { ModelFolder = Path.Combine(dataFolder, "models", options.ModelName) });

    // Only removes what Brollo made, because the folder can be chosen in the settings.
    public static void Remove(string dataFolder, ModelCatalog models)
    {
        var indexFolder = Path.Combine(dataFolder, "index");
        if (Directory.Exists(indexFolder))
        {
            foreach (var entry in new DirectoryInfo(indexFolder).GetFileSystemInfos().Where(IsPartOfIndex))
            {
                if (entry is DirectoryInfo thumbnails)
                {
                    thumbnails.Delete(recursive: true);
                }
                else
                {
                    entry.Delete();
                }
            }
        }

        foreach (var path in models.Parts.SelectMany(part => part.Files.Select(file => models.GetPath(part, file))))
        {
            var folder = Path.GetDirectoryName(path)!;
            if (Directory.Exists(folder))
            {
                File.Delete(path);
                foreach (var unfinished in Directory.GetFiles(folder, $"{Path.GetFileName(path)}.*.part"))
                {
                    File.Delete(unfinished);
                }

                RemoveWhenEmpty(folder);
            }
        }

        foreach (var name in new[] { "folders.json", "log.txt", "log.previous.txt" })
        {
            File.Delete(Path.Combine(dataFolder, name));
        }

        RemoveWhenEmpty(indexFolder);
        RemoveWhenEmpty(Path.Combine(dataFolder, "models"));
        RemoveWhenEmpty(dataFolder);
    }

    // The files and thumbnails of an index all start with the name that FolderList gives it.
    private static bool IsPartOfIndex(FileSystemInfo entry) => IndexName().IsMatch(entry.Name);

    [GeneratedRegex(@"^[0-9A-F]{16}\.")]
    private static partial Regex IndexName();

    private static void RemoveWhenEmpty(string folder)
    {
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
        }
    }
}
