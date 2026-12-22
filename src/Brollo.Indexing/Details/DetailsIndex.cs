using Brollo.Indexing.Database;
using Brollo.Indexing.Media;
using Brollo.Indexing.Places;

namespace Brollo.Indexing.Details;

public sealed class DetailsIndex(MediaIndex index)
{
    private readonly IndexDatabase _database = index.Database;

    public void Save(long fileId, MediaDetails details)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            """
            INSERT OR REPLACE INTO details (file_id, taken_ticks, latitude, longitude, is_own_date)
            VALUES ($file, $taken, $latitude, $longitude, $own)
            """,
            ("$file", fileId),
            ("$taken", details.TakenAt.Ticks),
            ("$latitude", details.Position?.Latitude),
            ("$longitude", details.Position?.Longitude),
            ("$own", details.HasOwnDate));
        command.ExecuteNonQuery();
    }

    public MediaDetails? Find(long fileId)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT taken_ticks, latitude, longitude, is_own_date FROM details WHERE file_id = $file", ("$file", fileId));
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new MediaDetails(
                new DateTime(reader.GetInt64(0)),
                reader.IsDBNull(1) ? null : new GeoPosition(reader.GetDouble(1), reader.GetDouble(2)),
                reader.GetBoolean(3))
            : null;
    }

    // Both days are included.
    public IReadOnlySet<long> GetFilesBetween(DateOnly? from, DateOnly? to)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand(
            "SELECT file_id FROM details WHERE taken_ticks BETWEEN $from AND $to",
            ("$from", (from ?? DateOnly.MinValue).ToDateTime(TimeOnly.MinValue).Ticks),
            ("$to", (to ?? DateOnly.MaxValue).ToDateTime(TimeOnly.MaxValue).Ticks));
        using var reader = command.ExecuteReader();
        var files = new HashSet<long>();
        while (reader.Read())
        {
            files.Add(reader.GetInt64(0));
        }

        return files;
    }
}
