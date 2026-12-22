using Brollo.Indexing.Scanning;
using Brollo.Search;

namespace Brollo.Cli;

internal static class ConsoleReport
{
    public static void Write(IndexingResult result)
    {
        foreach (var group in result.Skipped.GroupBy(file => file.Reason, file => file.Path))
        {
            var paths = group.ToArray();
            var files = paths.Length == 1 ? paths[0] : $"{paths.Length} files, such as {paths[0]}";
            Console.Error.WriteLine($"Skipped {files}: {group.Key}");
        }

        foreach (var folder in result.UnreadableFolders)
        {
            Console.Error.WriteLine($"Could not read folder {folder}, its files stay in the index");
        }

        Console.WriteLine($"{result.Analyzed} analyzed, {result.Unchanged} unchanged, {result.Removed} removed");
    }

    public static void Write(SearchResult result)
    {
        var moments = result.Moments.Select(moment => moment.Timestamp.ToString(@"h\:mm\:ss"));
        Console.WriteLine($"{result.Score,7:F3}  {result.Path}  {string.Join(", ", moments)}".TrimEnd());
    }
}
