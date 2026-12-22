using Brollo.Faces;
using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.People;

public sealed class PersonGrouping(MediaIndex index)
{
    private readonly IndexDatabase _database = index.Database;

    // Gives new faces a person, and removes people without faces. Only compares faces that the same model found.
    public void Update(string analysis, string model, CancellationToken cancellationToken)
    {
        // Grouping can take a minute the first time, so it does not keep the database locked.
        using var connection = _database.Open();
        var newFaces = ReadNewFaces(connection, analysis, model);
        var people = newFaces.Count > 0
            ? FaceGrouper.Group(ReadPeople(connection, analysis, model), newFaces, cancellationToken)
            : [];

        using var transaction = connection.BeginTransaction();
        foreach (var person in people.Where(person => person.NewFaces.Count > 0 || person.MergedIds.Count > 0))
        {
            SavePerson(connection, person);
        }

        using var clean = connection.CreateCommand(
            "DELETE FROM people WHERE NOT EXISTS (SELECT 1 FROM faces WHERE faces.person_id = people.id)");
        clean.ExecuteNonQuery();
        transaction.Commit();
    }

    private static List<FaceEmbedding> ReadNewFaces(SqliteConnection connection, string analysis, string model)
    {
        using var command = ReadFaces(connection, "faces.person_id IS NULL", analysis, model);
        using var reader = command.ExecuteReader();
        var faces = new List<FaceEmbedding>();
        while (reader.Read())
        {
            faces.Add(new FaceEmbedding(reader.GetInt64(0), ReadEmbedding(reader)));
        }

        return faces;
    }

    private static IEnumerable<PersonGroup> ReadPeople(SqliteConnection connection, string analysis, string model)
    {
        using var command = ReadFaces(connection, "faces.person_id IS NOT NULL", analysis, model);
        using var reader = command.ExecuteReader();
        var people = new Dictionary<long, PersonGroup>();
        while (reader.Read())
        {
            var id = reader.GetInt64(2);
            if (!people.TryGetValue(id, out var person))
            {
                person = new PersonGroup(id, isConfirmed: reader.GetBoolean(3));
                people.Add(id, person);
            }

            person.AddKnownFace(ReadEmbedding(reader));
        }

        return people.Values;
    }

    // Clear faces come first.
    private static SqliteCommand ReadFaces(
        SqliteConnection connection, string condition, string analysis, string model) =>
        connection.CreateCommand(
            $"""
            SELECT faces.id, faces.embedding, faces.person_id, people.is_confirmed
            FROM faces
            JOIN analyses ON analyses.file_id = faces.file_id AND analyses.name = $analysis AND analyses.model = $model
            LEFT JOIN people ON people.id = faces.person_id
            WHERE {condition}
            ORDER BY faces.quality DESC, faces.id
            """,
            ("$analysis", analysis),
            ("$model", model));

    private static float[] ReadEmbedding(SqliteDataReader reader) =>
        CompactVector.FromBytes(reader.GetFieldValue<byte[]>(1));

    // The user can change people during the grouping. Those changes win, and the next run takes care of what is left.
    private static void SavePerson(SqliteConnection connection, PersonGroup person)
    {
        if (person.Id is not { } id)
        {
            using var insert = connection.CreateCommand("INSERT INTO people (name) VALUES (NULL) RETURNING id");
            id = (long)insert.ExecuteScalar()!;
        }

        foreach (var merged in person.MergedIds)
        {
            using var move = connection.CreateCommand(
                """
                UPDATE faces SET person_id = $person
                WHERE person_id IN (SELECT id FROM people WHERE id = $merged AND NOT is_confirmed)
                    AND EXISTS (SELECT 1 FROM people WHERE id = $person)
                """,
                ("$person", id),
                ("$merged", merged));
            move.ExecuteNonQuery();
        }

        foreach (var face in person.NewFaces)
        {
            using var assign = connection.CreateCommand(
                """
                UPDATE faces SET person_id = $person
                WHERE id = $face AND person_id IS NULL AND EXISTS (SELECT 1 FROM people WHERE id = $person)
                """,
                ("$person", id),
                ("$face", face));
            assign.ExecuteNonQuery();
        }
    }
}
