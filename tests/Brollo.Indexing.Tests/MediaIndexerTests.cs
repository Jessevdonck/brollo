using System.Diagnostics;
using System.Numerics.Tensors;
using System.Security.AccessControl;
using System.Security.Principal;
using Brollo.Embeddings;
using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Scanning;
using Brollo.Video;
using ImageMagick;

namespace Brollo.Indexing.Tests;

public sealed class MediaIndexerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private int _embedded;

    private string Photos => Path.Combine(_root, "photos");

    private string Database => Path.Combine(_root, "index", "media.db");

    public MediaIndexerTests()
    {
        WritePhoto("red.png", MagickColors.Red);
        WritePhoto("trip/blue.png", MagickColors.Blue);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Stores_paths_relative_to_the_folder()
    {
        var result = Update();

        Assert.Equal(2, result.Analyzed);
        Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Unchanged_photos_are_not_analyzed_again()
    {
        Update();
        _embedded = 0;

        var result = Update();

        Assert.Equal(2, result.Unchanged);
        Assert.Equal(0, _embedded);
    }

    [Fact]
    public void Moving_the_folder_keeps_the_index_valid()
    {
        Update();
        var moved = Path.Combine(_root, "moved");
        Directory.Move(Photos, moved);

        Assert.Equal(2, Update(moved).Unchanged);
    }

    [Fact]
    public void Only_new_and_changed_photos_are_analyzed()
    {
        Update();
        _embedded = 0;
        WritePhoto("green.png", MagickColors.Green);
        WritePhoto("red.png", MagickColors.Yellow);
        File.SetLastWriteTimeUtc(Path.Combine(Photos, "red.png"), DateTime.UtcNow.AddMinutes(1));

        var result = Update();

        Assert.Equal(2, result.Analyzed);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(2, _embedded);
        Assert.Equal(["green.png", "red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Deleted_photos_leave_the_index()
    {
        Update();
        File.Delete(Path.Combine(Photos, "red.png"));

        Assert.Equal(1, Update().Removed);
        Assert.Equal(["trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void A_renamed_folder_keeps_its_analyses_and_the_names_of_people()
    {
        Update();
        _embedded = 0;
        NamePersonIn("trip/blue.png");
        using var connection = new MediaIndex(Database, "test-model").Database.Open();
        Directory.Move(Path.Combine(Photos, "trip"), Path.Combine(Photos, "holiday"));

        var result = Update();

        Assert.Equal((0, 2, 0), (result.Analyzed, result.Unchanged, result.Removed));
        Assert.Equal(0, _embedded);
        using var find = connection.CreateCommand(
            """
            SELECT files.path FROM files
            JOIN faces ON faces.file_id = files.id
            JOIN people ON people.id = faces.person_id
            WHERE people.name = 'Anna'
            """);
        Assert.Equal("holiday/blue.png", find.ExecuteScalar());
    }

    [Theory]
    [InlineData("other.png")]
    [InlineData("red.png")]
    public void Another_drive_on_the_same_path_leaves_a_copy_with_the_names(string nameOnOtherDrive)
    {
        Update();
        NamePersonIn("trip/blue.png");
        Directory.Delete(Photos, recursive: true);
        WritePhoto(nameOnOtherDrive, MagickColors.Green);

        Update();
        Update();

        var backup = Assert.Single(FindBackups());
        Assert.Equal([nameOnOtherDrive], IndexedPaths());
        File.Move(backup, Database, overwrite: true);
        Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
        Assert.Equal("Anna", Assert.Single(new PersonIndex(new MediaIndex(Database, "test-model")).GetPeople()).Name);
    }

    [Fact]
    public void Interrupted_scans_of_another_drive_keep_the_first_copy()
    {
        WritePhoto("green.png", MagickColors.Green);
        Update();
        NamePersonIn("trip/blue.png");
        NamePersonIn("red.png", id: 2, name: "Ben");
        Directory.Delete(Photos, recursive: true);
        WritePhoto("green.png", MagickColors.Yellow);
        WritePhoto("red.png", MagickColors.Yellow);

        for (var i = 0; i < 4; i++)
        {
            Assert.Throws<OperationCanceledException>(() => Update(isStopped: true));
        }

        var backup = Assert.Single(FindBackups());
        Update();
        NamePersonIn("red.png", id: 3, name: "Cleo");
        Directory.Delete(Photos, recursive: true);
        WritePhoto("other.png", MagickColors.Blue);
        File.Move(backup, Path.Combine(_root, "first"));
        Update();

        Assert.Single(FindBackups());
        File.Move(Path.Combine(_root, "first"), Database, overwrite: true);
        var people = new PersonIndex(new MediaIndex(Database, "test-model")).GetPeople();
        Assert.Equal(["Anna", "Ben"], people.Select(person => person.Name).Order());
    }

    [Fact]
    public void Without_names_or_with_most_files_left_there_is_no_copy()
    {
        WritePhoto("green.png", MagickColors.Green);
        Update();
        File.Delete(Path.Combine(Photos, "red.png"));
        File.Delete(Path.Combine(Photos, "green.png"));
        Update();
        WritePhoto("red.png", MagickColors.Red);
        Update();
        NamePersonIn("trip/blue.png");
        File.Delete(Path.Combine(Photos, "trip/blue.png"));

        Assert.Equal(1, Update().Removed);

        Assert.Empty(FindBackups());
    }

    [Fact]
    public void Only_the_last_copies_with_names_are_kept()
    {
        Update();
        NamePersonIn("red.png");
        foreach (var year in new[] { "2001", "2002", "2003" })
        {
            File.WriteAllText(Path.Combine(_root, "index", $"media.names-{year}-01-01-000000.backup"), "");
        }

        WritePhoto("green.png", MagickColors.Green);
        File.Delete(Path.Combine(Photos, "red.png"));
        File.Delete(Path.Combine(Photos, "trip/blue.png"));
        Update();

        Assert.Equal(3, FindBackups().Length);
        Assert.DoesNotContain(FindBackups(), path => path.Contains("2001"));
    }

    [Fact]
    public void An_empty_folder_does_not_clear_the_index()
    {
        Update();
        Directory.Delete(Photos, recursive: true);
        Directory.CreateDirectory(Photos);

        Assert.Equal(0, Update().Removed);
        Assert.Equal(2, IndexedPaths().Length);
    }

    [Fact]
    public void Unreadable_photos_are_skipped_and_lose_their_old_embedding()
    {
        Update();
        File.WriteAllText(Path.Combine(Photos, "red.png"), "not a photo");

        var result = Update();

        Assert.Equal("red.png", Assert.Single(result.Skipped).Path);
        Assert.Equal(["trip/blue.png"], IndexedPaths());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    public void A_damaged_photo_does_not_stop_the_others_and_is_retried_after_a_change(int size)
    {
        var path = Path.Combine(Photos, "red.png");
        File.WriteAllBytes(path, File.ReadAllBytes(path)[..size]);

        var result = Update();

        Assert.Equal("red.png", Assert.Single(result.Skipped).Path);
        Assert.Equal(["trip/blue.png"], IndexedPaths());

        WritePhoto("red.png", MagickColors.Red);
        Assert.Empty(Update().Skipped);
        Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Photos_in_an_unreadable_folder_stay_in_the_index()
    {
        Update();

        IndexingResult result;
        using (DenyReading(Path.Combine(Photos, "trip")))
        {
            result = Update();
        }

        Assert.Equal(["trip"], result.UnreadableFolders);
        Assert.Equal(0, result.Removed);
        Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void A_locked_photo_keeps_its_embedding_and_is_retried()
    {
        Update();
        var path = Path.Combine(Photos, "red.png");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal("red.png", Assert.Single(Update().Skipped).Path);
            Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
        }

        Assert.Equal(1, Update().Analyzed);
    }

    [Fact]
    public void The_library_of_Photos_is_only_skipped_on_a_Mac()
    {
        Directory.CreateDirectory(Path.Combine(Photos, "Photos Library.photoslibrary", "originals"));
        WritePhoto("Photos Library.photoslibrary/originals/red.png", MagickColors.Red);

        Update();

        string[] library = OperatingSystem.IsMacOS() ? [] : ["Photos Library.photoslibrary/originals/red.png"];
        Assert.Equal([.. library, "red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Folder_links_are_not_followed()
    {
        var link = Path.Combine(Photos, "trip", "loop");
        CreateFolderLink(link, Photos);

        var result = Update();
        Directory.Delete(link);

        Assert.Equal(2, result.Analyzed);
        Assert.Equal(["red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Sampled_video_frames_are_stored_with_their_time()
    {
        File.WriteAllText(Path.Combine(Photos, "clip.mp4"), "25");

        var result = Update();

        Assert.Equal(3, result.Analyzed);
        var frames = new MediaIndex(Database, "test-model").GetFrames().Where(frame => frame.Path == "clip.mp4");
        Assert.Equal([0, 10, 20], frames.Select(frame => frame.Timestamp!.Value.TotalSeconds));
    }

    [Fact]
    public void A_photo_with_the_name_of_a_video_is_a_photo()
    {
        File.Move(Path.Combine(Photos, "red.png"), Path.Combine(Photos, "red.mov"));

        Assert.Empty(Update().Skipped);

        var index = new MediaIndex(Database, "test-model");
        Assert.Equal(MediaKind.Photo, index.GetFiles().Single(file => file.Path == "red.mov").Kind);
        Assert.Equal(2, Update().Unchanged);
    }

    [Fact]
    public void A_broken_video_loses_its_frames_and_a_locked_one_keeps_them()
    {
        var broken = Path.Combine(Photos, "broken.mp4");
        var locked = Path.Combine(Photos, "locked.mp4");
        File.WriteAllText(broken, "5");
        File.WriteAllText(locked, "5");
        Update();
        File.WriteAllText(broken, "no longer a video");
        File.WriteAllText(locked, "15");

        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(["broken.mp4", "locked.mp4"], Update().Skipped.Select(file => file.Path));
        }

        Assert.Equal(["locked.mp4", "red.png", "trip/blue.png"], IndexedPaths());
    }

    [Fact]
    public void Without_ffmpeg_photos_are_indexed_and_videos_are_retried()
    {
        var withoutFfmpeg = new FfmpegFrameReader("no-such-ffmpeg", ImagePreprocessor.Size);
        var video = Path.Combine(Photos, "clip.mp4");
        File.WriteAllText(video, "5");
        Update();
        File.WriteAllText(video, "15");
        WritePhoto("green.png", MagickColors.Green);

        var result = Update(videoReader: withoutFfmpeg);

        Assert.Equal("clip.mp4", Assert.Single(result.Skipped).Path);
        Assert.Equal(["clip.mp4", "green.png", "red.png", "trip/blue.png"], IndexedPaths());
        Assert.Equal(1, Update().Analyzed);
    }

    [Fact]
    public void Another_model_is_refused()
    {
        Update();

        Assert.Throws<InvalidOperationException>(() => new MediaIndex(Database, "other-model"));
    }

    [Fact]
    public void Video_frames_keep_their_timestamps_and_are_replaced_together()
    {
        var index = new MediaIndex(Database, "test-model");
        var video = new MediaFile("clip.mp4", MediaKind.Video, 1, 1);
        FrameEmbedding FrameAt(double seconds) => new(TimeSpan.FromSeconds(seconds), [1f, 0f]);
        index.Save([(video, [FrameAt(0), FrameAt(2.5)])]);

        index.Save([(video, [FrameAt(1), FrameAt(3.5), FrameAt(7)])]);

        Assert.Equal([1, 3.5, 7], index.GetFrames().Select(frame => frame.Timestamp!.Value.TotalSeconds));
    }

    [Fact]
    public void Stored_embeddings_stay_close_to_the_original()
    {
        var random = new Random(1);
        float[] RandomUnitVector()
        {
            var vector = Enumerable.Range(0, 768).Select(_ => random.NextSingle() - 0.5f).ToArray();
            TensorPrimitives.Divide(vector, TensorPrimitives.Norm(vector), vector);
            return vector;
        }

        var original = RandomUnitVector();
        var index = new MediaIndex(Database, "test-model");
        index.Save([(new MediaFile("photo.jpg", MediaKind.Photo, 1, 1), [new FrameEmbedding(null, original)])]);

        var stored = Assert.Single(index.GetFrames()).Embedding;

        Assert.Equal(1f, TensorPrimitives.Dot(original, stored), 0.0001f);
        for (var i = 0; i < 100; i++)
        {
            var query = RandomUnitVector();
            Assert.Equal(TensorPrimitives.Dot(query, original), TensorPrimitives.Dot(query, stored), 0.001f);
        }
    }

    private IndexingResult Update(
        string? folder = null, IVideoFrameReader? videoReader = null, bool isStopped = false)
    {
        var index = new MediaIndex(Database, "test-model");
        var embedder = new FakeEmbedder(images => _embedded += images);
        return new MediaIndexer(index, embedder, videoReader ?? new FakeVideoReader()).Update(
            folder ?? Photos, cancellationToken: new CancellationToken(isStopped));
    }

    private string[] FindBackups() => Directory.GetFiles(Path.Combine(_root, "index"), "*.backup");

    private void NamePersonIn(string path, int id = 1, string name = "Anna")
    {
        var index = new MediaIndex(Database, "test-model");
        var file = index.GetFrames().Single(frame => frame.Path == path).FileId;
        new FaceIndex(index).Save(file, [new FoundFace(null, new FaceArea(0, 0, 1, 1), 1, [1f, 0f])]);
        using var connection = index.Database.Open();
        using var command = connection.CreateCommand(
            """
            INSERT INTO people (id, name, is_confirmed) VALUES ($id, $name, 1);
            UPDATE faces SET person_id = $id WHERE file_id = $file;
            """,
            ("$id", id),
            ("$name", name),
            ("$file", file));
        command.ExecuteNonQuery();
    }

    private string[] IndexedPaths()
    {
        var index = new MediaIndex(Database, "test-model");
        return [.. index.GetFrames().Select(frame => frame.Path)];
    }

    private sealed class FakeEmbedder(Action<int> onEmbed) : IMediaEmbedder
    {
        public float[][] EmbedImages(float[][] images)
        {
            onEmbed(images.Length);
            return [.. images.Select(_ => new[] { 1f, 0f })];
        }

        public float[] EmbedText(string text) => throw new NotSupportedException();

        public void UnloadImageModel()
        {
        }
    }

    // A file that contains a number becomes a static video of that many seconds.
    private sealed class FakeVideoReader : IVideoFrameReader
    {
        public IEnumerable<VideoFrame> Read(string path, CancellationToken cancellationToken = default) =>
            int.TryParse(File.ReadAllText(path), out var seconds)
                ? Enumerable.Range(0, seconds).Select(second => new VideoFrame(
                    TimeSpan.FromSeconds(second), new byte[ImagePreprocessor.ValueCount]))
                : throw new InvalidDataException("Not a video.");
    }

    private static IDisposable DenyReading(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(folder);
            File.SetUnixFileMode(folder, UnixFileMode.None);
            return new Cleanup(() =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(folder, mode);
                }
            });
        }

        var directory = new DirectoryInfo(folder);
        var rule = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var security = directory.GetAccessControl();
        security.AddAccessRule(rule);
        directory.SetAccessControl(security);
        return new Cleanup(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                security.RemoveAccessRule(rule);
                directory.SetAccessControl(security);
            }
        });
    }

    private static void CreateFolderLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        // A junction, because symbolic links need extra rights on Windows.
        using var process = Process.Start(new ProcessStartInfo("cmd", ["/c", "mklink", "/J", link, target])
        {
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private sealed class Cleanup(Action action) : IDisposable
    {
        public void Dispose() => action();
    }

    private void WritePhoto(string name, IMagickColor<byte> color)
    {
        var path = Path.Combine(Photos, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var image = new MagickImage(color, 20, 20);
        image.Write(path);
    }
}
