using Brollo.Faces;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Scanning;
using Brollo.Video;
using ImageMagick;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Tests;

public sealed class FaceAnalysisTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly FakeFaces _fake = new();

    public FaceAnalysisTests() => _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");

    public void Dispose()
    {
        _fake.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Faces_of_the_same_person_get_the_same_person()
    {
        AddPhoto("a.png", 0);
        AddPhoto("b.png", 90);
        Run();
        AddPhoto("c.png", 10);
        AddVideo("d.mp4", 95, seconds: [0, 12]);
        Run();

        var faces = ReadFaces();
        Assert.Equal(faces["a.png"], faces["c.png"]);
        Assert.Equal(faces["b.png"], faces["d.mp4"]);
        Assert.NotEqual(faces["a.png"], faces["b.png"]);
        Assert.Equal(["0", "12000"], Read("SELECT timestamp_ms FROM faces WHERE timestamp_ms IS NOT NULL"));
    }

    [Fact]
    public void Areas_are_relative_to_the_image()
    {
        AddPhoto("a.png", 0);

        Run();

        Assert.Equal(["0.10|0.40|0.20|0.60"], Read("SELECT printf('%.2f|%.2f|%.2f|%.2f', x, y, width, height) FROM faces"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a photo")]
    public void A_broken_photo_does_not_stop_the_others(string content)
    {
        AddPhoto("a.png", 0);
        AddPhoto("b.png", 0);
        AddPhoto("c.png", 0);
        File.WriteAllText(Path.Combine(_root, "b.png"), content);

        Assert.Equal("b.png", Assert.Single(Run()).Path);

        Assert.Equal(["a.png", "c.png"], ReadFaces().Keys.Order());
        Assert.Empty(Run());
    }

    [Fact]
    public void A_name_survives_when_all_photos_are_analyzed_again()
    {
        AddPhoto("a.png", 0);
        AddPhoto("b.png", 90);
        Run();
        var before = ReadFaces();
        Read($"UPDATE people SET name = 'Anna', is_confirmed = 1 WHERE id = {before["a.png"]}");

        AddPhoto("a.png", 5, modifiedTicks: 2);
        AddPhoto("b.png", 95, modifiedTicks: 2);
        Run();

        Assert.Equal(before, ReadFaces());
        Assert.Equal(["Anna"], Read("SELECT name FROM people WHERE name IS NOT NULL"));
    }

    [Theory]
    [InlineData(1, "Anna")]
    [InlineData(2)]
    public void A_named_person_stays_when_another_model_misses_the_face(long modifiedTicks, params string[] names)
    {
        AddPhoto("a.png", 0);
        AddPhoto("b.png", 90);
        Run();
        Read($"UPDATE people SET name = 'Anna', is_confirmed = 1 WHERE id = {ReadFaces()["a.png"]}");
        if (modifiedTicks > 1)
        {
            AddPhoto("a.png", 0, modifiedTicks);
        }

        _fake.FindsFaces = false;
        Run(model: "other");

        Assert.Equal(names, Read("SELECT name FROM people"));
        Assert.Equal(names.Length, ReadFaces().Count);
    }

    [Fact]
    public void Faces_of_a_model_with_another_embedding_size_are_replaced()
    {
        AddPhoto("a.png", 0);
        Run();
        _fake.EmbeddingSize = 3;

        Assert.Empty(Run(model: "larger"));

        Assert.Equal(["3"], Read("SELECT length(embedding) || '' FROM faces"));
        Assert.Single(ReadFaces());
    }

    [Fact]
    public void Faces_and_people_disappear_with_their_files()
    {
        AddPhoto("a.png", 0);
        Run();

        _index.Remove(["a.png"]);
        Run();

        Assert.Empty(Read("SELECT id FROM faces UNION ALL SELECT id FROM people"));
    }

    // The width of a test photo decides whose face is in it.
    private void AddPhoto(string name, uint angle, long modifiedTicks = 1)
    {
        using var image = new MagickImage(MagickColors.Gray, 100 + angle, 50);
        image.Write(Path.Combine(_root, name));
        _index.Save([(new MediaFile(name, MediaKind.Photo, 1, modifiedTicks), [new FrameEmbedding(null, [1f, 0f])])]);
    }

    private void AddVideo(string name, uint angle, int[] seconds)
    {
        using var image = new MagickImage(MagickColors.Gray, 100 + angle, 50);
        _fake.VideoFrame = image.ToByteArray(MagickFormat.Png);
        File.WriteAllText(Path.Combine(_root, name), "");
        _index.Save([(
            new MediaFile(name, MediaKind.Video, 1, 1),
            [.. seconds.Select(second => new FrameEmbedding(TimeSpan.FromSeconds(second), [1f, 0f]))])]);
    }

    private IReadOnlyList<SkippedFile> Run(string model = "model") => new AnalysisRunner(_index).Run(
        new FaceAnalysis(_index, new FaceIndex(_index), new PersonGrouping(_index), _fake, model, () => _fake),
        _root,
        cancellationToken: TestContext.Current.CancellationToken);

    private Dictionary<string, string> ReadFaces() =>
        Read("SELECT DISTINCT path || '|' || person_id FROM faces JOIN files ON files.id = file_id")
            .Select(row => row.Split('|'))
            .ToDictionary(row => row[0], row => row[1]);

    private string[] Read(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Path.Combine(_root, "index.db")};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
        {
            rows.Add(reader.GetString(0));
        }

        return [.. rows];
    }

    private sealed class FakeFaces : IFaceRecognizer, IVideoStillReader
    {
        public byte[] VideoFrame { get; set; } = [];

        public bool FindsFaces { get; set; } = true;

        public int EmbeddingSize { get; set; } = 2;

        public IReadOnlyList<RecognizedFace> Recognize(RgbImage image)
        {
            if (!FindsFaces)
            {
                return [];
            }

            var angle = (image.Width - 100) * MathF.PI / 180;
            var face = new DetectedFace(image.Width * 0.1f, 20, image.Width * 0.2f, 30, 0.9f, []);
            return [new RecognizedFace(face, [MathF.Cos(angle), MathF.Sin(angle), .. new float[EmbeddingSize - 2]])];
        }

        public Task<byte[]?> ReadAsync(
            string path, TimeSpan timestamp, int maxSize, CancellationToken cancellationToken) =>
            Task.FromResult<byte[]?>(VideoFrame);

        public void Dispose()
        {
        }
    }
}
