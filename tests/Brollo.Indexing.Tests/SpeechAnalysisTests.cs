using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Indexing.Texts;
using Brollo.Speech;
using Brollo.Video;

namespace Brollo.Indexing.Tests;

public sealed class SpeechAnalysisTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly SpeechIndex _speech;
    private readonly FakeSpeech _fake = new();

    public SpeechAnalysisTests()
    {
        _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _speech = new SpeechIndex(_index);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _fake.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Sentences_with_all_the_words_are_found()
    {
        Add("a.mp4", "We walked through the forests for hours");
        Add("b.mp4", "The forest is closed");
        Run();

        Assert.Equal(["a.mp4", "b.mp4"], Find("forest").Order());
        Assert.Equal(["a.mp4"], Find("walked forest"));
        Assert.Equal(TimeSpan.FromSeconds(1), _speech.Search("walked", 10)[0].Start);
    }

    [Theory]
    [InlineData("CAFE", true)]
    [InlineData("not", true)]
    [InlineData("\"caf\u00e9\" AND (", false)]
    [InlineData("?!", false)]
    [InlineData("sea", false)]
    public void Any_text_can_be_searched(string query, bool isFound)
    {
        Add("a.mp4", "This is not the caf\u00e9 of Sean");
        Run();

        Assert.Equal(isFound, Find(query).Length > 0);
    }

    [Fact]
    public void Only_new_changed_and_interrupted_files_are_analyzed()
    {
        Add("a.mp4", "first");
        Add("b.mp4", "second");
        _fake.Error = path => path.EndsWith("b.mp4", StringComparison.Ordinal) ? new IOException("Locked.") : null;
        Assert.Equal("b.mp4", Assert.Single(Run()).Path);

        _fake.Error = _ => null;
        _fake.Read.Clear();
        Run();
        Assert.Equal(["b.mp4"], _fake.Read);

        _fake.Read.Clear();
        Add("a.mp4", "changed", modifiedTicks: 2);
        Assert.Empty(Find("first"));
        Run();
        Assert.Equal(["a.mp4"], _fake.Read);
        Assert.Equal(["a.mp4"], Find("changed"));
    }

    [Fact]
    public void Another_model_analyzes_everything_again()
    {
        Add("a.mp4", "old words");
        Run();
        _fake.Texts["a.mp4"] = "new words";

        Run(model: "larger");

        Assert.Empty(Find("old"));
        Assert.Equal(["a.mp4"], Find("new"));
    }

    [Fact]
    public void Progress_starts_at_zero_and_ends_with_all_files()
    {
        Add("a.mp4", "hello");
        Add("b.mp4", "hello");
        var progress = new List<(int, int)>();

        new AnalysisRunner(_index).Run(
            new SpeechAnalysis(_speech, _fake, "small", () => _fake),
            _root,
            (done, total) => progress.Add((done, total)),
            cancellationToken: Cancellation);

        Assert.Equal([(0, 2), (1, 2), (2, 2)], progress);
    }

    [Fact]
    public void A_broken_file_is_reported_once()
    {
        Add("a.mp4", "hello");
        _fake.Error = _ => new InvalidDataException("Broken.");

        Assert.Equal("Broken.", Assert.Single(Run()).Reason);
        Assert.Empty(Run());
    }

    [Fact]
    public void An_unexpected_error_does_not_stop_the_other_files()
    {
        Add("a.mp4", "first");
        Add("b.mp4", "second");
        _fake.Error = path => path.EndsWith("a.mp4", StringComparison.Ordinal)
            ? new InvalidOperationException("Failed.")
            : null;

        Assert.Equal(new SkippedFile("a.mp4", "Failed."), Assert.Single(Run()));

        Assert.Equal(["b.mp4"], Find("second"));
        _fake.Error = _ => null;
        Assert.Empty(Run());
        Assert.Equal(["a.mp4"], Find("first"));
    }

    [Fact]
    public void Many_unexpected_errors_in_a_row_stop_the_analysis()
    {
        for (var i = 0; i < 9; i++)
        {
            Add($"{i}.mp4", "hello");
        }

        _fake.Error = path => path.EndsWith("3.mp4", StringComparison.Ordinal)
            ? null
            : new InvalidOperationException("Failed.");

        Assert.Equal(8, Run().Count);
        Assert.Equal(9, _fake.Read.Count);

        _fake.Read.Clear();
        _fake.Error = _ => new InvalidOperationException("Failed.");
        Assert.Equal(5, Run().Count);
        Assert.Equal(5, _fake.Read.Count);
        Assert.True(_fake.IsDisposed);
    }

    [Fact]
    public void A_broken_speech_model_stops_the_analysis()
    {
        for (var i = 0; i < 9; i++)
        {
            Add($"{i}.mp4", "hello");
        }

        var analysis = new SpeechAnalysis(_speech, _fake, "small", () => new FallbackRecognizer(
            _ => throw new SpeechFailedException("Broken model."), useGpu: true, _ => { }, TimeProvider.System));
        var skipped = new AnalysisRunner(_index).Run(analysis, _root, cancellationToken: Cancellation);

        Assert.Equal(5, skipped.Count);
        Assert.All(skipped, file => Assert.Equal("Broken model.", file.Reason));
    }

    [Fact]
    public void Removed_files_are_no_longer_found()
    {
        Add("a.mp4", "hello");
        Run();

        _index.Remove(["a.mp4"]);

        Assert.Empty(Find("hello"));
    }

    [Fact]
    public void Photos_are_left_alone_and_the_model_is_unloaded()
    {
        Add("a.mp4", "hello");
        Add("b.jpg", "a photo", kind: MediaKind.Photo);

        Run();

        Assert.Equal(["a.mp4"], _fake.Read);
        Assert.True(_fake.IsDisposed);
    }

    private void Add(string name, string text, long modifiedTicks = 1, MediaKind kind = MediaKind.Video)
    {
        File.WriteAllText(Path.Combine(_root, name), "");
        _fake.Texts[name] = text;
        _index.Save([(new MediaFile(name, kind, 1, modifiedTicks), [new FrameEmbedding(null, [1f, 0f])])]);
    }

    private IReadOnlyList<SkippedFile> Run(string model = "small") =>
        new AnalysisRunner(_index).Run(
            new SpeechAnalysis(_speech, _fake, model, () => _fake), _root, cancellationToken: Cancellation);

    private string[] Find(string query) => [.. _speech.Search(query, 10).Select(match => match.Path)];

    // Says the text that belongs to the last file that was read.
    private sealed class FakeSpeech : IAudioReader, ISpeechRecognizer
    {
        public Dictionary<string, string> Texts { get; } = [];

        public List<string> Read { get; } = [];

        public Func<string, Exception?> Error { get; set; } = _ => null;

        public bool IsDisposed { get; private set; }

        IEnumerable<AudioBlock> IAudioReader.Read(string path, CancellationToken cancellationToken)
        {
            Read.Add(Path.GetFileName(path));
            return Error(path) is { } error ? throw error : [new AudioBlock(TimeSpan.Zero, [])];
        }

        public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken) =>
            [new RecognizedText(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), Texts[Read[^1]], 0.9f)];

        public void Dispose() => IsDisposed = true;
    }
}
