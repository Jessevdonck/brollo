using Brollo.Embeddings;
using Brollo.Indexing.Media;

namespace Brollo.Indexing.Scanning;

internal sealed class PhotoAnalyzer(MediaIndex index, IMediaEmbedder embedder)
{
    public IReadOnlyList<SkippedFile> Analyze(string folder, MediaFile[] batch)
    {
        var prepared = batch.AsParallel().AsOrdered()
            .Select(file => (File: file, Result: Prepare(Path.Combine(folder, file.Path))))
            .ToArray();

        var readable = prepared.Where(photo => photo.Result.Values is not null).ToArray();
        if (readable.Length > 0)
        {
            var embeddings = embedder.EmbedImages([.. readable.Select(photo => photo.Result.Values!)]);
            index.Save(readable.Zip(embeddings, (photo, embedding) =>
                (photo.File, (IReadOnlyList<FrameEmbedding>)[new FrameEmbedding(null, embedding)])));
        }

        // Only invalid photos lose their old embedding. A locked photo keeps it and is retried on the next run,
        // because its stored size and date stay the same.
        index.Remove([.. prepared.Where(photo => photo.Result.IsInvalid).Select(photo => photo.File.Path)]);

        return [.. prepared
            .Where(photo => photo.Result.Values is null)
            .Select(photo => new SkippedFile(photo.File.Path, photo.Result.Error!))];
    }

    private static (float[]? Values, string? Error, bool IsInvalid) Prepare(string path)
    {
        try
        {
            return (ImagePreprocessor.Prepare(path), null, false);
        }
        catch (InvalidDataException exception)
        {
            return (null, exception.Message, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, exception.Message, false);
        }
    }
}
