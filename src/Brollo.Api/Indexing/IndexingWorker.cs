using System.Threading.Channels;
using Brollo.Api.Search;
using Brollo.Api.Thumbnails;
using Brollo.Descriptions;
using Brollo.Embeddings;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Places;
using Brollo.Video;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Indexing;

public sealed class IndexingWorker(
    MediaIndex index,
    IMediaEmbedder embedder,
    IVideoFrameReader videoReader,
    FrameLibrary library,
    ThumbnailStore thumbnails,
    IReadOnlyList<IMediaAnalysis> analyses,
    IOptions<LibraryOptions> options,
    ILogger<IndexingWorker> logger) : BackgroundService
{
    private const int MaxLoggedNames = 10;

    // One waiting request is enough: a scan always covers the whole folder.
    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    private volatile IndexingStatus _status = IndexingStatus.Idle;

    public IndexingStatus Status => _status;

    public void RequestScan() => _requests.Writer.TryWrite(true);

    // Has no time limit, because the models can't be closed while they are in use.
    public override Task StopAsync(CancellationToken cancellationToken) => base.StopAsync(CancellationToken.None);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Scanning is synchronous; without this it would delay the start of the web server.
        await Task.Yield();
        library.Reload();
        RequestScan();
        try
        {
            await foreach (var _ in _requests.Reader.ReadAllAsync(stoppingToken))
            {
                Scan(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Opening another folder stops the scan while the app is still running, which is not a failure.
        }
    }

    private void Scan(CancellationToken cancellationToken)
    {
        _status = IndexingStatus.Idle with { Running = true, LastResult = _status.LastResult };
        try
        {
            var indexer = new MediaIndexer(index, embedder, videoReader, options.Value.BatchSize, logger);
            var result = Update(indexer, cancellationToken);
            LogSkipped(result.Skipped);
            thumbnails.RemoveStale(index);
            _status = _status with { LastResult = result };
            result = result with { Skipped = [.. result.Skipped, .. RunAnalyses(cancellationToken)] };
            _status = _status with { Running = false, Analysis = null, LastResult = result };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Scanning the media folder failed");
            _status = _status with { Running = false, Analysis = null, Error = "Scanning the media folder failed. See the log." };
        }
    }

    private IndexingResult Update(MediaIndexer indexer, CancellationToken cancellationToken)
    {
        try
        {
            return indexer.Update(options.Value.MediaRoot, OnProgress, cancellationToken);
        }
        finally
        {
            // The analyses need the memory of the GPU for their own models.
            embedder.UnloadImageModel();

            // Files that were finished before an error must be searchable too.
            if (!cancellationToken.IsCancellationRequested)
            {
                library.Reload();
            }
        }
    }

    // Can take hours, so a new scan goes first. After that, the analyses continue where they stopped.
    private List<SkippedFile> RunAnalyses(CancellationToken cancellationToken)
    {
        var runner = new AnalysisRunner(index, logger);
        var skipped = new List<SkippedFile>();
        foreach (var analysis in analyses)
        {
            try
            {
                var unreadable = runner.Run(
                    analysis,
                    options.Value.MediaRoot,
                    (done, total) => _status = _status with { Analysis = analysis.Name, Done = done, Total = total },
                    () => _requests.Reader.Count > 0,
                    cancellationToken);
                LogSkipped(unreadable);
                skipped.AddRange(unreadable);
            }
            catch (Exception exception) when (exception is DescriberUnavailableException or PlaceListException)
            {
                logger.LogWarning("{Problem}", exception.Message);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The files stay searchable, so this does not make the scan a failure.
                logger.LogError(exception, "The analysis {Name} failed", analysis.Name);
            }
        }

        return skipped;
    }

    // One line for each reason, because a missing FFmpeg skips every video.
    private void LogSkipped(IReadOnlyList<SkippedFile> skipped)
    {
        foreach (var group in skipped.GroupBy(file => file.Reason, file => file.Path))
        {
            var paths = group.ToArray();
            var names = string.Join(", ", paths.Take(MaxLoggedNames));
            var others = paths.Length > MaxLoggedNames ? $" and {paths.Length - MaxLoggedNames} more" : "";
            logger.LogWarning("Skipped {Count} file(s), {Files}: {Reason}", paths.Length, names + others, group.Key);
        }
    }

    private void OnProgress(int done, int total)
    {
        library.ReloadIfDue();
        _status = _status with { Done = done, Total = total };
    }
}
