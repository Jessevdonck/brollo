namespace Brollo.Api.Desktop;

public static class DataRemover
{
    public static void AskAndRemove(string dataFolder)
    {
        const string question =
            "Do you also want to delete the search index, the names you gave to people and the downloaded models?\n\n"
            + "Your photos and videos are not touched. Choose No if you want to install Brollo again.";
        if (Directory.Exists(dataFolder) && DesktopApp.Ask(question))
        {
            Remove(dataFolder);
        }
    }

    // Only removes what Brollo made, because the folder can be chosen in the settings.
    public static void Remove(string dataFolder)
    {
        foreach (var name in new[] { "index", "models" })
        {
            var folder = Path.Combine(dataFolder, name);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        foreach (var name in new[] { "folders.json", "log.txt", "log.previous.txt" })
        {
            File.Delete(Path.Combine(dataFolder, name));
        }

        if (!Directory.EnumerateFileSystemEntries(dataFolder).Any())
        {
            Directory.Delete(dataFolder);
        }
    }
}
