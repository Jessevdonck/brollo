using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.People;

public sealed class PersonIndex(MediaIndex index)
{
    // Leaves out strangers in the background, unless the user gave them a name or made the group.
    private const int MinFiles = 2;
    private const int MinFaces = 4;

    private readonly IndexDatabase _database = index.Database;

    // People with a name come first, and then the people with the most files.
    public IReadOnlyList<Person> GetPeople()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            """
            SELECT people.id, people.name, count(DISTINCT faces.file_id) AS files, faces.id, max(faces.quality)
            FROM people JOIN faces ON faces.person_id = people.id
            GROUP BY people.id
            HAVING people.is_confirmed OR files >= $files OR count(*) >= $faces
            ORDER BY people.name IS NULL, files DESC, people.id
            """,
            ("$files", MinFiles),
            ("$faces", MinFaces));
        using var reader = command.ExecuteReader();
        var people = new List<Person>();
        while (reader.Read())
        {
            people.Add(new Person(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt64(3)));
        }

        return people;
    }

    public IReadOnlyList<(long Id, string Name)> GetNames()
    {
        using var connection = _database.Open();
        return ReadNames(connection);
    }

    // The clearest faces come first.
    public PersonFaces GetFaces(long personId, int limit)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            """
            SELECT faces.id, files.id, files.path, files.kind, faces.timestamp_ms, count(*) OVER ()
            FROM faces JOIN files ON files.id = faces.file_id
            WHERE faces.person_id = $person
            ORDER BY faces.quality DESC, faces.id
            LIMIT $limit
            """,
            ("$person", personId),
            ("$limit", limit));
        using var reader = command.ExecuteReader();
        var total = 0;
        var faces = new List<PersonFace>();
        while (reader.Read())
        {
            total = reader.GetInt32(5);
            faces.Add(new PersonFace(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                (MediaKind)reader.GetInt32(3),
                reader.IsDBNull(4) ? null : TimeSpan.FromMilliseconds(reader.GetInt64(4))));
        }

        return new PersonFaces(total, faces);
    }

    public IReadOnlySet<long> GetFilesWithAll(IReadOnlyList<long> personIds)
    {
        using var connection = _database.Open();
        var files = personIds.Select(person => ReadFiles(connection, person)).ToArray();
        return files.Length == 0
            ? new HashSet<long>()
            : files.Aggregate((all, next) =>
            {
                all.IntersectWith(next);
                return all;
            });
    }

    public IReadOnlySet<long> GetFilesWithAny(IReadOnlyList<long> personIds)
    {
        using var connection = _database.Open();
        return personIds.SelectMany(person => ReadFiles(connection, person)).ToHashSet();
    }

    // The times in every video where one of these people is in view, with the clearest faces first.
    public ILookup<long, TimeSpan> GetAppearances(IReadOnlyList<long> personIds)
    {
        using var connection = _database.Open();
        var appearances = new List<(long FileId, TimeSpan Time, double Quality)>();
        foreach (var person in personIds)
        {
            using var command = connection.CreateCommand(
                "SELECT file_id, timestamp_ms, quality FROM faces WHERE person_id = $person AND timestamp_ms IS NOT NULL",
                ("$person", person));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                appearances.Add((
                    reader.GetInt64(0), TimeSpan.FromMilliseconds(reader.GetInt64(1)), reader.GetDouble(2)));
            }
        }

        return appearances
            .OrderByDescending(appearance => appearance.Quality)
            .ToLookup(appearance => appearance.FileId, appearance => appearance.Time);
    }

    // When someone else already has this name, both only become one person if that is the intention. It has no undo.
    public NamingResult SetName(long personId, string name, bool joinExisting)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var find = connection.CreateCommand("SELECT 1 FROM people WHERE id = $person", ("$person", personId));
        if (find.ExecuteScalar() is null)
        {
            return new NamingResult(NamingStatus.UnknownPerson, personId);
        }

        var target = FindByName(connection, name) ?? personId;
        if (target != personId && !joinExisting)
        {
            return new NamingResult(NamingStatus.NameExists, target);
        }

        if (target == personId)
        {
            Execute(
                connection,
                "UPDATE people SET name = $name, is_confirmed = 1 WHERE id = $person",
                ("$name", name),
                ("$person", personId));
        }
        else
        {
            Execute(
                connection,
                """
                UPDATE faces SET person_id = $target WHERE person_id = $person;
                DELETE FROM people WHERE id = $person;
                """,
                ("$target", target),
                ("$person", personId));
        }

        transaction.Commit();
        return new NamingResult(NamingStatus.Done, target);
    }

    // The person stays confirmed, so the group stays in the list. Returns false when the person does not exist.
    public bool RemoveName(long personId)
    {
        using var connection = _database.Open();
        return Execute(connection, "UPDATE people SET name = NULL WHERE id = $person", ("$person", personId)) > 0;
    }

    // Moves faces that were in the wrong group to the person with this name, or to a new person.
    // Returns that person, or null when none of the faces exist.
    public long? MoveFaces(IReadOnlyCollection<long> faceIds, string? name)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        var target = (name is null ? null : FindByName(connection, name)) ?? AddPerson(connection, name);
        var moved = 0;
        foreach (var face in faceIds)
        {
            // Confirming the old person stops the next grouping from putting them together again.
            Execute(
                connection,
                "UPDATE people SET is_confirmed = 1 WHERE id = (SELECT person_id FROM faces WHERE id = $face)",
                ("$face", face));
            moved += Execute(
                connection,
                "UPDATE faces SET person_id = $target WHERE id = $face",
                ("$face", face),
                ("$target", target));
        }

        Execute(
            connection,
            "DELETE FROM people WHERE NOT EXISTS (SELECT 1 FROM faces WHERE faces.person_id = people.id)");
        if (moved == 0)
        {
            return null;
        }

        transaction.Commit();
        return target;
    }

    private static HashSet<long> ReadFiles(SqliteConnection connection, long personId)
    {
        using var command = connection.CreateCommand(
            "SELECT DISTINCT file_id FROM faces WHERE person_id = $person", ("$person", personId));
        using var reader = command.ExecuteReader();
        var files = new HashSet<long>();
        while (reader.Read())
        {
            files.Add(reader.GetInt64(0));
        }

        return files;
    }

    // SQLite only ignores the case of letters without accents.
    private static long? FindByName(SqliteConnection connection, string name) =>
        ReadNames(connection)
            .Where(person => string.Equals(
                person.Name.Normalize(), name.Normalize(), StringComparison.OrdinalIgnoreCase))
            .Select(person => (long?)person.Id)
            .FirstOrDefault();

    private static List<(long Id, string Name)> ReadNames(SqliteConnection connection)
    {
        using var command = connection.CreateCommand("SELECT id, name FROM people WHERE name IS NOT NULL ORDER BY id");
        using var reader = command.ExecuteReader();
        var names = new List<(long, string)>();
        while (reader.Read())
        {
            names.Add((reader.GetInt64(0), reader.GetString(1)));
        }

        return names;
    }

    private static long AddPerson(SqliteConnection connection, string? name)
    {
        using var command = connection.CreateCommand(
            "INSERT INTO people (name, is_confirmed) VALUES ($name, 1) RETURNING id", ("$name", name));
        return (long)command.ExecuteScalar()!;
    }

    private static int Execute(
        SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand(sql, parameters);
        return command.ExecuteNonQuery();
    }
}
