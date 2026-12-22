namespace Brollo.Places;

// The cities in every square of one degree, so only the ones nearby have to be compared.
internal sealed class CityGrid(IEnumerable<City> cities)
{
    private const double EarthRadius = 6371;
    private const double KilometersPerDegree = 111;

    private readonly ILookup<(int Latitude, int Longitude), City> _squares =
        cities.ToLookup(city => ((int)Math.Floor(city.Latitude), WrapLongitude(Math.Floor(city.Longitude))));

    public IEnumerable<(City City, double Distance)> FindWithin(double kilometers, double latitude, double longitude) =>
        GetSquaresAround(kilometers, latitude, longitude)
            .SelectMany(square => _squares[square])
            .Where(city => Math.Abs(city.Latitude - latitude) * KilometersPerDegree <= kilometers)
            .Select(city => (City: city, Distance: GetDistance(latitude, longitude, city)))
            .Where(entry => entry.Distance <= kilometers);

    private static IEnumerable<(int Latitude, int Longitude)> GetSquaresAround(
        double kilometers, double latitude, double longitude)
    {
        // A degree of longitude gets shorter towards the poles.
        var width = KilometersPerDegree * Math.Cos(double.DegreesToRadians(Math.Min(Math.Abs(latitude) + 1, 89.9)));
        var reach = Math.Min((int)Math.Ceiling(kilometers / width), 180);
        for (var row = -1; row <= 1; row++)
        {
            for (var column = -reach; column <= reach; column++)
            {
                yield return ((int)Math.Floor(latitude) + row, WrapLongitude(Math.Floor(longitude) + column));
            }
        }
    }

    private static int WrapLongitude(double longitude) => (int)(((longitude + 540) % 360) - 180);

    // The haversine formula, in kilometers.
    private static double GetDistance(double latitude, double longitude, City city)
    {
        var height = Math.Sin(double.DegreesToRadians(city.Latitude - latitude) / 2);
        var width = Math.Sin(double.DegreesToRadians(city.Longitude - longitude) / 2);
        var part = (height * height) + (width * width
            * Math.Cos(double.DegreesToRadians(latitude)) * Math.Cos(double.DegreesToRadians(city.Latitude)));
        return 2 * EarthRadius * Math.Asin(Math.Sqrt(Math.Min(part, 1)));
    }
}
