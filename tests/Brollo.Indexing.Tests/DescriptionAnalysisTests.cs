using Brollo.Descriptions;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;
using Brollo.Indexing.Texts;
using Brollo.Video;

namespace Brollo.Indexing.Tests;

public sealed class DescriptionAnalysisTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly DescriptionIndex _descriptions;
    private readonly FakeDescriber _fake = new();

    public DescriptionAnalysisTests()
    {
        _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _descriptions = new DescriptionIndex(_index);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Every_part_of_a_video_gets_its_own_description()
    {
        AddVideo("a.mp4", [0, 10, 20, 30, 40, 50, 60, 70, 80, 130, 140]);
        _fake.Answers = new Queue<string?>(["A woman cooks fish.", "A boy plays outside."]);

        Run();

        Assert.Equal([["0", "20", "40", "60", "80"], ["130", "140"]], _fake.Frames);
        var match = Assert.Single(_descriptions.Search("playing boys", 10));
        Assert.Equal(("a.mp4", 130), (match.Path, match.Start.TotalSeconds));
        Assert.Single(_descriptions.Search("cooking", 10));
        Assert.True(_fake.IsUnloaded);
    }

    [Fact]
    public void A_part_without_an_answer_is_left_out()
    {
        AddVideo("a.mp4", [0, 130]);
        _fake.Answers = new Queue<string?>([null, "A boy."]);

        Run();

        Assert.Equal(130, Assert.Single(_descriptions.Search("boy", 10)).Start.TotalSeconds);
    }

    [Fact]
    public void Only_allowed_files_count_for_the_limit()
    {
        AddVideo("a.mp4", [0]);
        AddVideo("b.mp4", [0]);
        _fake.Answers = new Queue<string?>(["A boy.", "A boy in a garden."]);
        Run();
        var other = _index.GetFrames().Single(frame => frame.Path == "b.mp4").FileId;

        Assert.Equal("b.mp4", Assert.Single(_descriptions.Search("boy", 1, new HashSet<long> { other })).Path);
        Assert.Empty(_descriptions.Search("boy", 1, new HashSet<long>()));
    }

    [Fact]
    public void A_part_that_fails_is_reported_and_tried_again()
    {
        AddVideo("a.mp4", [0, 130]);
        _fake.Answers = new Queue<string?>(["fail", "A boy."]);

        Assert.Equal("a.mp4", Assert.Single(Run()).Path);
        Assert.Single(_descriptions.Search("boy", 10));
        _fake.Answers = new Queue<string?>(["A girl.", "A boy."]);

        Assert.Empty(Run());
        Assert.Single(_descriptions.Search("girl", 10));
        Assert.Single(_descriptions.Search("boy", 10));
    }

    [Fact]
    public void Descriptions_disappear_when_the_video_changes()
    {
        AddVideo("a.mp4", [0]);
        _fake.Answers = new Queue<string?>(["A boy."]);
        Run();

        AddVideo("a.mp4", [0], modifiedTicks: 2);

        Assert.Empty(_descriptions.Search("boy", 10));
    }

    private void AddVideo(string name, int[] seconds, long modifiedTicks = 1)
    {
        File.WriteAllText(Path.Combine(_root, name), "");
        _index.Save([(
            new MediaFile(name, MediaKind.Video, 1, modifiedTicks),
            [.. seconds.Select(second => new FrameEmbedding(TimeSpan.FromSeconds(second), [1f, 0f]))])]);
    }

    private IReadOnlyList<SkippedFile> Run() => new AnalysisRunner(_index).Run(
        new DescriptionAnalysis(_index, _descriptions, _fake, "small", _fake),
        _root,
        cancellationToken: TestContext.Current.CancellationToken);

    // An image contains its time as text.
    private sealed class FakeDescriber : IVideoDescriber, IVideoStillReader
    {
        public Queue<string?> Answers { get; set; } = [];

        public List<string[]> Frames { get; } = [];

        public bool IsUnloaded { get; private set; }

        public Task<byte[]?> ReadAsync(
            string path, TimeSpan timestamp, int maxSize, CancellationToken cancellationToken) =>
            Task.FromResult<byte[]?>(System.Text.Encoding.UTF8.GetBytes($"{timestamp.TotalSeconds}"));

        public string? Describe(IReadOnlyList<byte[]> frames, CancellationToken cancellationToken)
        {
            Frames.Add([.. frames.Select(System.Text.Encoding.UTF8.GetString)]);
            return Answers.Dequeue() is var answer && answer == "fail" ? throw new IOException("Failed.") : answer;
        }

        public void Unload() => IsUnloaded = true;
    }
}
