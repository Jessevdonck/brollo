using Brollo.Api.Search;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;

namespace Brollo.Api.Tests;

public sealed class NameFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly Dictionary<long, string> _names = [];
    private readonly NameFinder _finder;

    public NameFinderTests()
    {
        var index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        index.Save([(new MediaFile("a.jpg", MediaKind.Photo, 1, 1), [new FrameEmbedding(null, [1f, 0f])])]);
        string[] names = ["Anna", "Anna Maria", "Zo\u00eb", "Bram", "Casper Smit", "Dirk Jan", "D\u00eerk Smit"];
        new FaceIndex(index).Save(
            index.GetFrames().Single().FileId,
            [.. names.Select(_ => new FoundFace(null, new FaceArea(0, 0, 1, 1), 1, [1f, 0f]))]);
        var people = new PersonIndex(index);
        for (var i = 0; i < names.Length; i++)
        {
            _names[people.MoveFaces([i + 1], names[i])!.Value] = names[i];
        }

        _finder = new NameFinder(people);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("anna", "Anna", null)]
    [InlineData("Anna Maria", "Anna Maria", null)]
    [InlineData("zoe", "Zo\u00eb", null)]
    [InlineData("photos of Anna and Bram", "Anna, Bram", null)]
    [InlineData("Anna, Bram", "Anna, Bram", null)]
    [InlineData("Bram in the forest", "Bram", "in the forest")]
    [InlineData("Bram's birthday", "Bram", "birthday")]
    [InlineData("a banana with Anna", "Anna", "a banana with")]
    [InlineData("bramble in Vienna", "", null)]
    [InlineData("foto's van Anna en Bram", "Anna, Bram", null)]
    [InlineData("Casper", "Casper Smit", null)]
    [InlineData("casper smit and Casper", "Casper Smit", null)]
    [InlineData("Smit", "", null)]
    [InlineData("Dirk", "Dirk Jan, D\u00eerk Smit", null)]
    [InlineData("dirk and Bram", "Bram, Dirk Jan, D\u00eerk Smit", null)]
    [InlineData("Dirk Jan", "Dirk Jan", null)]
    [InlineData("the video", "", null)]
    public void Names_become_a_filter_and_the_rest_stays_the_query(string query, string names, string? rest)
    {
        var found = _finder.Find(query);

        Assert.Equal(names, string.Join(", ", (found?.People ?? []).Select(person => person.Name).Order()));
        Assert.All(found?.People ?? [], person => Assert.Equal(_names[person.Id], person.Name));
        Assert.Equal(rest, found?.Rest);
    }
}
