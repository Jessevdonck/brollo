namespace Brollo.Api.Models;

public static class ModelFolderFinder
{
    // An installed app keeps its models in the data folder. "dotnet run" starts in the folder of the project, while the
    // models are in the folder of the repository.
    public static string Find(string modelFolder, string dataFolder, string start)
    {
        if (modelFolder.Length == 0 || Path.IsPathFullyQualified(modelFolder))
        {
            return modelFolder;
        }

        var inDataFolder = Path.GetFullPath(modelFolder, dataFolder);
        if (Directory.Exists(inDataFolder))
        {
            return inDataFolder;
        }

        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
        {
            var path = Path.GetFullPath(modelFolder, folder.FullName);
            if (Directory.Exists(path))
            {
                return path;
            }
        }

        return inDataFolder;
    }
}
