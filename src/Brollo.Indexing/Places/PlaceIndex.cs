using System.Text.Json;
using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Brollo.Places;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Places;

public sealed class PlaceIndex(MediaIndex index)
{
    private const string PlaceColumns = "places.id, city, region, country, other_names";

    private readonly IndexDatabase _database = index.Database;

    // Countries, regions and cities, with the most files first.
    public IReadOnlyList<PlaceCount> GetPlaces()
    {
        using var connection = _database.Open();
        return [.. ReadPlaces(connection)
            .SelectMany(entry => entry.Place.Labels, (entry, label) => (Label: label, entry.FileCount))
            .AggregateBy(entry => entry.Label, 0, (count, entry) => count + entry.FileCount)
            .Select(entry => new PlaceCount(entry.Key, entry.Value))
            .OrderByDescending(place => place.FileCount)
            .ThenBy(place => place.Label, StringComparer.Ordinal)];
    }

    public IReadOnlySet<long> GetFilesIn(string place)
    {
        using var connection = _database.Open();
        var matches = ReadPlaces(connection).Where(entry => entry.Place.IsIn(place)).Select(entry => entry.Place.Id);
        using var command = connection.CreateCommand(
            "SELECT file_id FROM file_places WHERE place_id IN (SELECT value FROM json_each($places))",
            ("$places", JsonSerializer.Serialize(matches)));
        using var reader = command.ExecuteReader();
        var files = new HashSet<long>();
        while (reader.Read())
        {
            files.Add(reader.GetInt64(0));
        }

        return files;
    }

    public FilePlace? Find(long fileId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            $"""
            SELECT {PlaceColumns}, is_estimated
            FROM file_places JOIN places ON places.id = place_id
            WHERE file_id = $file
            """,
            ("$file", fileId));
        using var reader = command.ExecuteReader();
        return reader.Read() ? new FilePlace(ReadPlace(reader), reader.GetBoolean(5)) : null;
    }

    private static List<(Place Place, int FileCount)> ReadPlaces(SqliteConnection connection)
    {
        using var command = connection.CreateCommand(
            $"SELECT {PlaceColumns}, count(*) FROM file_places JOIN places ON places.id = place_id GROUP BY places.id");
        using var reader = command.ExecuteReader();
        var places = new List<(Place, int)>();
        while (reader.Read())
        {
            places.Add((ReadPlace(reader), reader.GetInt32(5)));
        }

        return places;
    }

    private static Place ReadPlace(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4));
}
