using Brollo.Descriptions;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Video;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brollo.Indexing.Analyses;

public sealed class AnalysisRunner(MediaIndex index, ILogger? logger = null)
{
    // When this many files in a row fail for an unknown reason, the model is probably broken.
    private const int MaxFailuresInARow = 5;

    private readonly ILogger _logger = logger ?? NullLogger.Instance;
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
        var failures = 0;
        onProgress?.Invoke(0, files.Length);
        try
        {
            // The next run continues with the files that are left.
            for (var i = 0; i < files.Length && shouldPause?.Invoke() != true; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (Analyze(analysis, folder, files[i], cancellationToken) is { } problem)
                    {
                        skipped.Add(problem);
                    }
                    else
                    {
                        failures = 0;
                    }
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested
                    && exception is not DescriberUnavailableException)
                {
                    _logger.LogError(
                        exception, "The analysis {Name} failed for {File}", analysis.Name, files[i].Path);
                    skipped.Add(new SkippedFile(files[i].Path, exception.Message));
                    if (++failures == MaxFailuresInARow)
                    {
                        _logger.LogError(
                            "The analysis {Name} stopped, because {Count} files in a row failed", analysis.Name, failures);
                        break;
                    }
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
