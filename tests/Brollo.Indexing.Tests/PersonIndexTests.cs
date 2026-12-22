using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;

namespace Brollo.Indexing.Tests;

public sealed class PersonIndexTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;
    private readonly MediaIndex _index;
    private readonly FaceIndex _faces;
    private readonly PersonIndex _people;

    public PersonIndexTests()
    {
        _index = new MediaIndex(Path.Combine(_root, "index.db"), "test-model");
        _faces = new FaceIndex(_index);
        _people = new PersonIndex(_index);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void People_with_a_name_and_people_in_several_files_are_listed()
    {
        Add("a.jpg", 0, 90);
        Add("b.jpg", 0, 90);
        Add("c.jpg", 0, 180);
        Group();
        Assert.Equal([3, 2], _people.GetPeople().Select(person => person.FileCount));

        _people.SetName(PersonIn("c.jpg", 180), "Zoe", joinExisting: true);

        Assert.Equal(["Zoe", null, null], _people.GetPeople().Select(person => person.Name));
    }

    [Fact]
    public void Giving_two_people_the_same_name_makes_them_one_person()
    {
        Add("a.jpg", 0);
        Add("b.jpg", 90);
        Group();
        var anna = PersonIn("a.jpg", 0);

        Assert.Equal(new(NamingStatus.Done, anna), _people.SetName(anna, "Anna", joinExisting: false));
        Assert.Equal(
            new(NamingStatus.NameExists, anna), _people.SetName(PersonIn("b.jpg", 90), "anna", joinExisting: false));
        Assert.NotEqual(anna, PersonIn("b.jpg", 90));
        Assert.Equal(
            new(NamingStatus.Done, anna), _people.SetName(PersonIn("b.jpg", 90), "anna", joinExisting: true));

        var person = Assert.Single(_people.GetPeople());
        Assert.Equal(("Anna", 2), (person.Name, person.FileCount));
        Assert.Equal(NamingStatus.UnknownPerson, _people.SetName(12345, "Nobody", joinExisting: false).Status);
    }

    [Fact]
    public void A_person_without_the_name_stays_in_the_list()
    {
        Add("a.jpg", 0);
        Group();
        var anna = PersonIn("a.jpg", 0);
        _people.SetName(anna, "Anna", joinExisting: false);

        Assert.True(_people.RemoveName(anna));

        var person = Assert.Single(_people.GetPeople());
        Assert.Equal((anna, null), (person.Id, person.Name));
        Assert.Empty(_people.GetNames());
        Assert.False(_people.RemoveName(12345));
    }

    [Theory]
    [InlineData("\u00c9lise", "\u00e9lise", true)]
    [InlineData("\u00c9lise", "E\u0301lise", true)]
    [InlineData("\u00c9lise", "Elise", false)]
    public void Names_with_accents_ignore_the_case(string first, string second, bool isSame)
    {
        Add("a.jpg", 0);
        Add("b.jpg", 90);
        Group();
        _people.SetName(PersonIn("a.jpg", 0), first, joinExisting: true);

        _people.SetName(PersonIn("b.jpg", 90), second, joinExisting: true);

        Assert.Equal(isSame ? 1 : 2, _people.GetPeople().Count);
    }

    [Fact]
    public void Files_must_have_all_the_people()
    {
        Add("a.jpg", 0, 90);
        Add("b.jpg", 0);
        Group();
        var (first, second) = (PersonIn("a.jpg", 0), PersonIn("a.jpg", 90));

        Assert.Equal([FileId("a.jpg"), FileId("b.jpg")], _people.GetFilesWithAll([first]).Order());
        Assert.Equal([FileId("a.jpg")], _people.GetFilesWithAll([first, second]));
        Assert.Empty(_people.GetFilesWithAll([first, 12345]));
        Assert.Equal([FileId("a.jpg"), FileId("b.jpg")], _people.GetFilesWithAny([first, second]).Order());
        Assert.Empty(_people.GetFilesWithAny([12345]));
    }

    [Fact]
    public void Moved_faces_stay_out_of_the_old_group()
    {
        Add("a.jpg", 0);
        Add("b.jpg", 10);
        Add("c.jpg", 20);
        Group();
        var wrong = _people.GetFaces(PersonIn("a.jpg", 0), 10).Faces.Single(face => face.Path == "c.jpg");

        var target = _people.MoveFaces([wrong.Id], name: null);
        Add("d.jpg", 5);
        Group();

        Assert.Equal(target, PersonIn("c.jpg", 20));
        Assert.Contains(_people.GetPeople(), person => person.Id == target);
        Assert.NotEqual(target, PersonIn("a.jpg", 0));
        Assert.Equal(PersonIn("a.jpg", 0), PersonIn("b.jpg", 10));
        Assert.Null(_people.MoveFaces([12345], "Nobody"));
        Assert.DoesNotContain(_people.GetPeople(), person => person.Name == "Nobody");
    }

    [Fact]
    public void Moving_faces_to_a_name_uses_the_person_with_that_name()
    {
        Add("a.jpg", 0);
        Add("b.jpg", 90);
        Group();
        var anna = PersonIn("a.jpg", 0);
        _people.SetName(anna, "Anna", joinExisting: true);

        _people.MoveFaces([.. _people.GetFaces(PersonIn("b.jpg", 90), 10).Faces.Select(face => face.Id)], "Anna");

        Assert.Equal(2, _people.GetFaces(anna, 1).Total);
        Assert.Single(_people.GetFaces(anna, 1).Faces);
        Assert.Equal(["a.jpg", "b.jpg"], _people.GetFaces(anna, 10).Faces.Select(face => face.Path).Order());
        Assert.Single(_people.GetPeople());
    }

    // Faces with angles close to each other are similar. The angle is also stored as the position.
    private void Add(string name, params int[] angles)
    {
        _index.Save([(new MediaFile(name, MediaKind.Photo, 1, 1), [new FrameEmbedding(null, [1f, 0f])])]);
        var id = FileId(name);
        _faces.Save(id, [.. angles.Select(angle => new FoundFace(
            null, new FaceArea(angle, 0, 1, 1), 1, [MathF.Cos(angle * MathF.PI / 180), MathF.Sin(angle * MathF.PI / 180)]))]);
        using var connection = _index.Database.Open();
        using var mark = connection.CreateCommand(
            "INSERT INTO analyses (file_id, name, model) VALUES ($file, 'faces', 'model')", ("$file", id));
        mark.ExecuteNonQuery();
    }

    private void Group() => new PersonGrouping(_index).Update("faces", "model", TestContext.Current.CancellationToken);

    private long PersonIn(string name, int angle)
    {
        using var connection = _index.Database.Open();
        using var command = connection.CreateCommand(
            "SELECT person_id FROM faces WHERE file_id = $file AND x = $x", ("$file", FileId(name)), ("$x", angle));
        return (long)command.ExecuteScalar()!;
    }

    private long FileId(string name) => _index.GetFrames().First(frame => frame.Path == name).FileId;
}
