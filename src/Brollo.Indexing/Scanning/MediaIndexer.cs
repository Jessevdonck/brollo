using Brollo.Embeddings;
using Brollo.Indexing.Media;
using Brollo.Video;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brollo.Indexing.Scanning;

public sealed class MediaIndexer(
    MediaIndex index, IMediaEmbedder embedder, IVideoFrameReader videoReader, int batchSize = 8, ILogger? logger = null)
{
    private readonly ILogger _logger = logger ?? NullLogger.Instance;
    private readonly PhotoAnalyzer _photos = new(index, embedder);
    private readonly VideoAnalyzer _videos = new(index, embedder, videoReader, batchSize);

    public IndexingResult Update(
        string folder, Action<int, int>? onProgress = null, CancellationToken cancellationToken = default)
    {
        var scan = MediaScanner.Scan(folder);
        var known = index.GetFiles().ToDictionary(file => file.Path);
        var files = scan.Files.Select(file => FindKind(folder, file, known.GetValueOrDefault(file.Path))).ToArray();
        var missing = FindMissing(scan, known.Keys);
        var moves = MoveDetector.Find(
            missing.Select(path => known[path]), files.Where(file => !known.ContainsKey(file.Path)));
        index.Move(moves);
        var removed = missing.Except(moves.Select(move => move.From.Path)).ToArray();
        var changed = files
            .Where(file => known.GetValueOrDefault(file.Path) != file)
            .Except(moves.Select(move => move.To))
            .ToArray();

        // When most files are gone or different, this is probably another drive with the same letter.
        var lost = removed.Length + changed.Count(file => known.ContainsKey(file.Path));
        if (IsMost(lost) && index.BackUpNames() is { } backup)
        {
            _logger.LogWarning(
                "{Lost} of the {Known} files are gone or different. A copy of the index with the names of people is at {Backup}",
                lost, known.Count, backup);
        }

        index.Remove(removed);
        var skipped = new List<SkippedFile>();
        var done = 0;
        foreach (var batch in CreateBatches(changed))
        {
            cancellationToken.ThrowIfCancellationRequested();
            skipped.AddRange(Analyze(folder, batch, cancellationToken));
            done += batch.Length;
            onProgress?.Invoke(done, changed.Length);
        }

        if (!IsMost(skipped.Count(file => known.ContainsKey(file.Path))))
        {
            index.FinishReplacingFiles();
        }

        return new IndexingResult(
            changed.Length - skipped.Count,
            files.Length - changed.Length,
            removed.Length,
            skipped,
            scan.UnreadableFolders);

        bool IsMost(int count) => count * 2 > known.Count;
    }

    // Only opens new and changed files, because opening every file makes the scan of a large folder slow.
    private static MediaFile FindKind(string folder, MediaFile file, MediaFile? known) =>
        known is not null && file == known with { Kind = file.Kind }
            ? known
            : file with { Kind = MediaKindDetector.Detect(Path.Combine(folder, file.Path)) };

    // An empty folder is probably a drive that is not mounted, so keep the index.
    private static string[] FindMissing(ScanResult scan, IEnumerable<string> known) =>
        scan.Files.Count == 0
            ? []
            : [.. known
                .Except(scan.Files.Select(file => file.Path))
                .Where(path => !scan.IsInUnreadableFolder(path))];

    // Photos first, because they are searchable much sooner. A video fills batches with its own frames.
    private IEnumerable<MediaFile[]> CreateBatches(MediaFile[] files) =>
    [
        .. files.Where(file => file.Kind == MediaKind.Photo).Chunk(batchSize),
        .. files.Where(file => file.Kind == MediaKind.Video).Chunk(1),
    ];

    private IReadOnlyList<SkippedFile> Analyze(
        string folder, MediaFile[] batch, CancellationToken cancellationToken) =>
        batch[0].Kind == MediaKind.Photo
            ? _photos.Analyze(folder, batch)
            : _videos.Analyze(folder, batch[0], cancellationToken) is { } skipped ? [skipped] : [];
}
