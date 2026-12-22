using System.Text;
using Brollo.Cli;
using Brollo.Embeddings;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Search;
using Brollo.Video;

const int maxResults = 20;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

try
{
    var options = CliOptions.Parse(args);
    using var embedder = new ModelEmbedder(options.ModelFolder, useGpu: true, new WarningLogger<ModelEmbedder>());
    var index = new MediaIndex(options.IndexPath, Path.GetFileName(options.ModelFolder));
    var indexer = new MediaIndexer(index, embedder, new FfmpegFrameReader("ffmpeg", ImagePreprocessor.Size));
    ConsoleReport.Write(indexer.Update(
        options.MediaFolder,
        (done, total) => Console.WriteLine($"Processed {done} of {total} new or changed files")));

    var search = new MediaSearch(new InMemoryFrameSearch(index.GetFrames()));
    var queries = new QueryEmbedder(embedder);
    Console.WriteLine("Type what you want to find. An empty line stops the app.");
    while (ReadQuery() is { } query)
    {
        var results = search.Search([queries.Embed(query)], maxResults, options.MinScore);
        foreach (var result in results)
        {
            ConsoleReport.Write(result);
        }

        if (results.Count == 0)
        {
            Console.WriteLine($"No matches with a score of at least {options.MinScore:F3}.");
        }
    }

    return 0;
}
catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static string? ReadQuery()
{
    Console.Write("\n> ");
    var query = Console.ReadLine();
    return string.IsNullOrWhiteSpace(query) ? null : query;
}
