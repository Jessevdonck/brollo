namespace Brollo.Indexing.Places;

// In degrees. North and east are positive.
public sealed record GeoPosition(double Latitude, double Longitude)
{
    // Cameras without a GPS signal often write 0, 0, which is in the sea.
    public static GeoPosition? Create(double? latitude, double? longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 && (latitude != 0 || longitude != 0)
            ? new GeoPosition(latitude.Value, longitude.Value)
            : null;
}
