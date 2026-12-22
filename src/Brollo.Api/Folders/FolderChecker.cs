using System.Data.Common;
using Brollo.Indexing.Media;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Folders;

public sealed class FolderChecker(FolderList folders, IOptions<LibraryOptions> options)
{
    // Returns null when the folder can be opened.
    public string? FindProblem(string folder)
    {
        if (FindReadProblem(folder) is { } problem)
        {
            return problem;
        }

        var indexPath = folders.GetIndexPath(folder);
        return ContainsIndex(folder, indexPath)
            ? "Brollo keeps its own files in this folder. Choose a folder inside it."
            : FindIndexProblem(indexPath);
    }

    // Returns null when the content of the folder can be listed.
    public static string? FindReadProblem(string folder)
    {
        if (!Path.IsPathFullyQualified(folder))
        {
            return "Enter the full path of the folder.";
        }

        if (!Directory.Exists(folder))
        {
            return "This folder does not exist.";
        }

        return CanRead(folder) ? null : "Brollo is not allowed to read this folder.";
    }

    private static bool CanRead(string folder)
    {
        try
        {
            _ = Directory.EnumerateFileSystemEntries(folder).Any();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Also looks at the other indexes, because their thumbnails would be found as photos.
    private bool ContainsIndex(string folder, string indexPath) =>
        folders.GetAll().Select(known => known.IndexPath).Append(indexPath).Any(path =>
            !new LibraryOptions { MediaFolder = folder, IndexPath = path }.IsIndexOutsideMediaFolder);

    private string? FindIndexProblem(string indexPath)
    {
        try
        {
            _ = new MediaIndex(indexPath, options.Value.ModelName);
            return null;
        }
        catch (InvalidOperationException exception)
        {
            return exception.Message;
        }
        catch (Exception exception) when (exception is DbException or IOException or UnauthorizedAccessException)
        {
            return "The index of this folder can't be opened.";
        }
    }
}
