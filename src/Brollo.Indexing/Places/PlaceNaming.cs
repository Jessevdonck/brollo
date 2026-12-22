using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Brollo.Places;
using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Places;

// Turns positions into places. A file without a position gets the place of the file that was made closest in time on
// the same day, because most cameras have no GPS but a phone does. Another version names all positions again.
public sealed class PlaceNaming(MediaIndex index, string version, Func<IPlaceFinder> loadFinder)
{
    private const string VersionSetting = "places";

    private readonly IndexDatabase _database = index.Database;

    // Only writes at the end and only what changed, so other changes to the index do not have to wait.
    public void Update(CancellationToken cancellationToken)
    {
        using var connection = _database.Open();
        var startsOver = Settings.Get(connection, VersionSetting) != version;
        var found = FindPlaces(ReadPositions(connection, startsOver), cancellationToken);
        var estimates = PlaceEstimator.Estimate(ReadDatedFiles(connection, found, startsOver)).ToDictionary();
        var old = ReadReplaceable(connection, startsOver);
        var outdated = old.Keys.Where(file => !estimates.ContainsKey(file) && !found.ContainsKey(file)).ToArray();
        var changed = estimates.Where(estimate => old.GetValueOrDefault(estimate.Key) != estimate.Value).ToArray();
        if (!startsOver && found.Count + outdated.Length + changed.Length == 0)
        {
            return;
        }

        using var transaction = connection.BeginTransaction();
        foreach (var place in found.Values.DistinctBy(place => place.Id))
        {
            SavePlace(connection, place);
        }

        foreach (var (file, place) in found)
        {
            SaveFile(connection, file, place.Id, isEstimated: false);
        }

        foreach (var (file, place) in changed)
        {
            SaveFile(connection, file, place, isEstimated: true);
        }

        foreach (var file in outdated)
        {
            using var delete = connection.CreateCommand("DELETE FROM file_places WHERE file_id = $file", ("$file", file));
            delete.ExecuteNonQuery();
        }

        Settings.Set(connection, VersionSetting, version);
        transaction.Commit();
    }

    private Dictionary<long, Place> FindPlaces(
        IReadOnlyList<(long FileId, GeoPosition Position)> positions, CancellationToken cancellationToken)
    {
        var places = new Dictionary<long, Place>();
        if (positions.Count == 0)
        {
            return places;
        }

        var finder = loadFinder();
        foreach (var (file, position) in positions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (finder.FindNearest(position.Latitude, position.Longitude) is { } place)
            {
                places[file] = place;
            }
        }

        return places;
    }

    private static List<(long FileId, GeoPosition Position)> ReadPositions(
        SqliteConnection connection, bool includeNamed)
    {
        using var command = connection.CreateCommand(
            """
            SELECT details.file_id, latitude, longitude
            FROM details LEFT JOIN file_places ON file_places.file_id = details.file_id
            WHERE latitude IS NOT NULL AND (place_id IS NULL OR is_estimated OR $named)
            """,
            ("$named", includeNamed));
        using var reader = command.ExecuteReader();
        var positions = new List<(long, GeoPosition)>();
        while (reader.Read())
        {
            positions.Add((reader.GetInt64(0), new GeoPosition(reader.GetDouble(1), reader.GetDouble(2))));
        }

        return positions;
    }

    // The date of the file itself often says when it was copied, so it can't be used here.
    private static List<DatedFile> ReadDatedFiles(
        SqliteConnection connection, Dictionary<long, Place> found, bool ignoreNamed)
    {
        using var command = connection.CreateCommand(
            """
            SELECT details.file_id, taken_ticks, latitude IS NOT NULL, CASE WHEN NOT is_estimated THEN place_id END
            FROM details LEFT JOIN file_places ON file_places.file_id = details.file_id
            WHERE is_own_date
            """);
        using var reader = command.ExecuteReader();
        var files = new List<DatedFile>();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            var place = ignoreNamed || reader.IsDBNull(3) ? found.GetValueOrDefault(id)?.Id : reader.GetInt64(3);
            files.Add(new DatedFile(id, new DateTime(reader.GetInt64(1)), reader.GetBoolean(2), place));
        }

        return files;
    }

    private static Dictionary<long, long> ReadReplaceable(SqliteConnection connection, bool includeNamed)
    {
        using var command = connection.CreateCommand(
            "SELECT file_id, place_id FROM file_places WHERE is_estimated OR $named", ("$named", includeNamed));
        using var reader = command.ExecuteReader();
        var places = new Dictionary<long, long>();
        while (reader.Read())
        {
            places[reader.GetInt64(0)] = reader.GetInt64(1);
        }

        return places;
    }

    private static void SavePlace(SqliteConnection connection, Place place)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO places (id, city, region, country, other_names) VALUES ($id, $city, $region, $country, $names)
            ON CONFLICT (id) DO UPDATE SET
                city = excluded.city, region = excluded.region, country = excluded.country,
                other_names = excluded.other_names
            """,
            ("$id", place.Id),
            ("$city", place.City),
            ("$region", place.Region),
            ("$country", place.Country),
            ("$names", place.OtherNames));
        command.ExecuteNonQuery();
    }

    private static void SaveFile(SqliteConnection connection, long fileId, long placeId, bool isEstimated)
    {
        using var command = connection.CreateCommand(
            "INSERT OR REPLACE INTO file_places (file_id, place_id, is_estimated) VALUES ($file, $place, $estimated)",
            ("$file", fileId),
            ("$place", placeId),
            ("$estimated", isEstimated));
        command.ExecuteNonQuery();
    }
}
