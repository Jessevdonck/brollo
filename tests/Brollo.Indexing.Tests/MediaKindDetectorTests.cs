using System.Text;
using Brollo.Indexing.Media;
using Brollo.Indexing.Scanning;

namespace Brollo.Indexing.Tests;

public sealed class MediaKindDetectorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("a.jpg", "....ftypqt  ", MediaKind.Video)]
    [InlineData("a.png", "....ftypisom", MediaKind.Video)]
    [InlineData("a.jpg", "....ftypheic", MediaKind.Photo)]
    [InlineData("a.mov", "\u00FF\u00D8\u00FF\u00E0", MediaKind.Photo)]
    [InlineData("a.mp4", "\u0089PNG\r\n", MediaKind.Photo)]
    [InlineData("a.avi", "RIFF....WEBP", MediaKind.Photo)]
    [InlineData("a.webp", "RIFF....AVI ", MediaKind.Video)]
    [InlineData("a.jpg", "something else", MediaKind.Photo)]
    [InlineData("a.mov", "", MediaKind.Video)]
    public void The_content_goes_before_the_name(string name, string content, MediaKind expected)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(content));

        Assert.Equal(expected, MediaKindDetector.Detect(path));
    }

    [Fact]
    public void Without_the_file_the_name_decides() =>
        Assert.Equal(MediaKind.Video, MediaKindDetector.Detect(Path.Combine(_root, "gone.mp4")));
}
