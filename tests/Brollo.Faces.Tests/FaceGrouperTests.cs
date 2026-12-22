namespace Brollo.Faces.Tests;

public class FaceGrouperTests
{
    [Fact]
    public void Similar_faces_become_one_person()
    {
        var people = Group([], [Face(1, 0), Face(2, 90), Face(3, 20), Face(4, 100)]);

        Assert.Equal([[1, 3], [2, 4]], people.Select(person => person.NewFaces));
        Assert.All(people, person => Assert.Null(person.Id));
    }

    [Fact]
    public void New_faces_join_known_people()
    {
        var people = Group([Person(7, 0), Person(8, 90)], [Face(1, 80), Face(2, 180)]);

        Assert.Empty(people.Single(person => person.Id == 7).NewFaces);
        Assert.Equal([1], people.Single(person => person.Id == 8).NewFaces);
        Assert.Equal([2], people.Single(person => person.Id is null).NewFaces);
    }

    [Fact]
    public void Groups_that_became_similar_are_merged_into_the_confirmed_person()
    {
        var people = Group([Person(7, 0), Person(8, 50, isConfirmed: true)], [Face(1, 0)]);

        var person = Assert.Single(people);
        Assert.Equal((8, 3), (person.Id, person.FaceCount));
        Assert.Equal([7], person.MergedIds);
        Assert.Equal([1], person.NewFaces);
    }

    [Fact]
    public void Confirmed_people_are_never_merged()
    {
        var people = Group(
            [Person(7, 0, isConfirmed: true), Person(8, 30, isConfirmed: true)], [Face(1, 28)]);

        Assert.Equal(2, people.Count);
        Assert.Equal([1], people.Single(person => person.Id == 8).NewFaces);
    }

    private static IReadOnlyList<PersonGroup> Group(PersonGroup[] people, FaceEmbedding[] faces) =>
        FaceGrouper.Group(people, faces, TestContext.Current.CancellationToken);

    private static FaceEmbedding Face(long id, double degrees) => new(id, Embedding(degrees));

    private static PersonGroup Person(long id, double degrees, bool isConfirmed = false)
    {
        var person = new PersonGroup(id, isConfirmed);
        person.AddKnownFace(Embedding(degrees));
        return person;
    }

    // Faces are similar when their angles are close: 0.4 is about 66 degrees.
    private static float[] Embedding(double degrees) =>
        [(float)Math.Cos(degrees * Math.PI / 180), (float)Math.Sin(degrees * Math.PI / 180)];
}
