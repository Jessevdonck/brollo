using Brollo.Video;

namespace Brollo.Indexing;

public sealed class AnalysisRunner(MediaIndex index)
{
    private readonly AnalysisLog _log = new(index.Database);

    public IReadOnlyList<SkippedFile> Run(
        IMediaAnalysis analysis,
        string folder,
        Action<int, int>? onProgress = null,
        Func<bool>? shouldPause = null,
        CancellationToken cancellationToken = default)
    {
        var files = _log.GetPending(analysis.Name, analysis.Model)
            .Where(file => analysis.Supports(file.Kind))
            .ToArray();
        var skipped = new List<SkippedFile>();
        onProgress?.Invoke(0, files.Length);
        try
        {
            // The next run continues with the files that are left.
            for (var i = 0; i < files.Length && shouldPause?.Invoke() != true; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Analyze(analysis, folder, files[i], cancellationToken) is { } problem)
                {
                    skipped.Add(problem);
                }

                onProgress?.Invoke(i + 1, files.Length);
            }

            analysis.Complete(cancellationToken);
        }
        finally
        {
            analysis.Unload();
        }

        return skipped;
    }

    private SkippedFile? Analyze(
        IMediaAnalysis analysis, string folder, PendingFile file, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, file.Path);
        try
        {
            // FFmpeg reports a locked file like a broken one, so check that first.
            File.OpenRead(path).Dispose();
            analysis.Analyze(file.Id, path, cancellationToken);
            _log.MarkDone(file.Id, analysis.Name, analysis.Model);
            return null;
        }
        catch (InvalidDataException exception)
        {
            // Trying again only helps after the file has changed.
            _log.MarkDone(file.Id, analysis.Name, analysis.Model);
            return new SkippedFile(file.Path, exception.Message);
        }
        catch (Exception exception) when (exception
            is IOException or UnauthorizedAccessException or FfmpegMissingException)
        {
            return new SkippedFile(file.Path, exception.Message);
        }
    }
}
