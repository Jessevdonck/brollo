using System.Collections.Concurrent;
using System.Diagnostics;
using Brollo.Api.Indexing;
using Brollo.Api.Search;
using Brollo.Api.Thumbnails;
using Brollo.Embeddings;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Video;
using ImageMagick;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Tests;

public sealed class IndexingWorkerTests : IDisposable
{
    // Only a test that hangs needs this long, but a busy computer can need several seconds.
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);

    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly SteppingEmbedder _embedder = new();
    private FrameLibrary _library = null!;
    private IndexingWorker _worker = null!;
    private readonly MessageLogger _logger = new();
    private IReadOnlyList<IMediaAnalysis> _analyses = [];

    public IndexingWorkerTests()
    {
        var media = Directory.CreateDirectory(Path.Combine(_root, "media")).FullName;
        foreach (var name in new[] { "a.png", "b.png", "c.png" })
        {
            using var image = new MagickImage(MagickColors.Red, 20, 20);
            image.Write(Path.Combine(media, name));
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _worker.Dispose();
        _embedder.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Finished_files_are_searchable_during_the_scan()
    {
        await Start(refreshInterval: TimeSpan.Zero);
        _embedder.Allow(2);

        await WaitUntil(() => Find().Length == 2);
        Assert.True(_worker.Status.Running);

        _embedder.Allow(1);
        await WaitUntil(() => !_worker.Status.Running);
        Assert.Equal(["a.png", "b.png", "c.png"], Find());
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task The_previous_result_stays_visible_during_a_new_scan()
    {
        _embedder.Allow(3);
        await Start(refreshInterval: TimeSpan.Zero);
        await WaitUntil(() => _worker.Status is { Running: false, LastResult: not null });
        File.SetLastWriteTimeUtc(Path.Combine(_root, "media", "a.png"), DateTime.UtcNow.AddMinutes(1));

        _worker.RequestScan();

        await WaitUntil(() => _worker.Status.Running);
        Assert.Equal(3, _worker.Status.LastResult?.Analyzed);
        _embedder.Allow(1);
        await WaitUntil(() => !_worker.Status.Running);
        Assert.Equal(1, _worker.Status.LastResult?.Analyzed);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task Files_finished_before_an_error_are_searchable()
    {
        _embedder.Allow(3);
        _embedder.FailFrom = 3;

        await Start(refreshInterval: TimeSpan.FromHours(1));

        await WaitUntil(() => _worker.Status.Error is not null);
        Assert.Equal(["a.png", "b.png"], Find());
        Assert.Equal(1, _embedder.UnloadCount);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task An_empty_photo_is_named_in_the_log_and_does_not_stop_the_scan()
    {
        _embedder.Allow(2);
        File.WriteAllText(Path.Combine(_root, "media", "b.png"), "");

        await Start(refreshInterval: TimeSpan.Zero);

        await WaitUntil(() => _worker.Status is { Running: false, LastResult: not null });
        Assert.Null(_worker.Status.Error);
        Assert.Equal(["a.png", "c.png"], Find());
        Assert.Contains("Skipped 1 file(s), b.png: The file is empty.", _logger.Messages);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task The_log_names_only_the_first_files_with_the_same_problem()
    {
        _embedder.Allow(3);
        for (var i = 10; i < 22; i++)
        {
            File.WriteAllText(Path.Combine(_root, "media", $"{i}.png"), "");
        }

        await Start(refreshInterval: TimeSpan.Zero);

        await WaitUntil(() => _worker.Status is { Running: false, LastResult: not null });
        var names = string.Join(", ", Enumerable.Range(10, 10).Select(i => $"{i}.png"));
        Assert.Contains($"Skipped 12 file(s), {names} and 2 more: The file is empty.", _logger.Messages);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task A_new_scan_goes_before_the_rest_of_an_analysis()
    {
        _embedder.Allow(3);
        var analysis = new FakeAnalysis();
        _analyses = [analysis];
        analysis.OnAnalyze = () =>
        {
            if (analysis.Files.Count == 1)
            {
                Assert.Equal("fake", _worker.Status.Analysis);
                Assert.Equal(3, _worker.Status.LastResult?.Analyzed);
                _worker.RequestScan();
            }
        };

        await Start(refreshInterval: TimeSpan.Zero);

        await WaitUntil(() => _worker.Status is { Running: false } && analysis.Files.Count == 3);
        Assert.Equal(["a.png", "b.png", "c.png"], analysis.Files);
        Assert.Equal(2, analysis.UnloadCount);
        Assert.Null(_worker.Status.Error);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task The_image_model_is_unloaded_before_the_analyses()
    {
        _embedder.Allow(3);
        var unloaded = new List<int>();
        _analyses = [new FakeAnalysis { OnAnalyze = () => unloaded.Add(_embedder.UnloadCount) }];

        await Start(refreshInterval: TimeSpan.Zero);

        await WaitUntil(() => _worker.Status is { Running: false, LastResult: not null });
        Assert.Equal([1, 1, 1], unloaded);
        await _worker.StopAsync(Cancellation);
    }

    [Fact]
    public async Task A_failed_analysis_does_not_make_the_scan_fail()
    {
        _embedder.Allow(3);
        var broken = new FakeAnalysis { OnAnalyze = () => throw new InvalidOperationException("No model.") };
        var working = new FakeAnalysis();
        _analyses = [broken, working];

        await Start(refreshInterval: TimeSpan.Zero);

        await WaitUntil(() => _worker.Status is { Running: false, LastResult: not null });
        Assert.Null(_worker.Status.Error);
        Assert.Equal(1, broken.UnloadCount);
        Assert.Equal(3, working.Files.Count);
        await _worker.StopAsync(Cancellation);
    }

    private Task Start(TimeSpan refreshInterval)
    {
        var options = Options.Create(new LibraryOptions
        {
            MediaFolder = Path.Combine(_root, "media"),
            IndexPath = Path.Combine(_root, "index.db"),
            BatchSize = 1,
        });
        var index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _library = new FrameLibrary(index, refreshInterval, new StoppedClock());
        _worker = new IndexingWorker(
            index,
            _embedder,
            new FfmpegFrameReader("ffmpeg", ImagePreprocessor.Size),
            _library,
            new ThumbnailStore(options),
            _analyses,
            options,
            _logger);
        return _worker.StartAsync(Cancellation);
    }

    private string[] Find() => [.. _library.Current.Search([[1f, 0f]], 10, 0.5f).Select(result => result.Path)];

    private static async Task WaitUntil(Func<bool> condition)
    {
        var waiting = Stopwatch.StartNew();
        while (!condition() && waiting.Elapsed < MaxWait)
        {
            await Task.Delay(10, Cancellation);
        }

        Assert.True(condition(), "Waited too long.");
    }

    private sealed class MessageLogger : ILogger<IndexingWorker>
    {
        public ConcurrentQueue<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, exception));
    }

    private sealed class FakeAnalysis : IMediaAnalysis
    {
        public List<string> Files { get; } = [];

        public Action OnAnalyze { get; set; } = () => { };

        public int UnloadCount { get; private set; }

        public string Name => "fake";

        public string Model => "test";

        public bool Supports(MediaKind kind) => true;

        public void Analyze(long fileId, string path, CancellationToken cancellationToken)
        {
            Files.Add(Path.GetFileName(path));
            OnAnalyze();
        }

        public void Complete(CancellationToken cancellationToken)
        {
        }

        public void Unload() => UnloadCount++;
    }

    // Makes every reload take no time, so only the refresh interval decides when the next one is due.
    private sealed class StoppedClock : TimeProvider
    {
        public override long GetTimestamp() => 0;
    }

    // Waits for permission before every batch, so a test can look at a scan that is halfway.
    private sealed class SteppingEmbedder : IMediaEmbedder, IDisposable
    {
        private readonly SemaphoreSlim _steps = new(0);
        private int _batches;

        public int FailFrom { get; set; } = int.MaxValue;

        public int UnloadCount { get; private set; }

        public void Allow(int batches) => _steps.Release(batches);

        public float[][] EmbedImages(float[][] images)
        {
            Assert.True(_steps.Wait(MaxWait, Cancellation));
            if (++_batches >= FailFrom)
            {
                throw new InvalidOperationException("The model failed.");
            }

            return [.. images.Select(_ => new[] { 1f, 0f })];
        }

        public float[] EmbedText(string text) => throw new NotSupportedException();

        public void UnloadImageModel() => UnloadCount++;

        public void Dispose() => _steps.Dispose();
    }
}
