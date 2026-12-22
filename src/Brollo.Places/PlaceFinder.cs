namespace Brollo.Places;

public sealed class PlaceFinder : IPlaceFinder
{
    private const double MaxDistance = 50;
    private const int LargeCity = 100_000;

    // Change this when the same position can get another place.
    private const int RulesVersion = 1;

    private readonly CityGrid _cities;

    internal PlaceFinder(IEnumerable<City> cities) => _cities = new CityGrid(RemoveParts([.. cities]));

    public static bool CanLoad(string folder) => CityList.Files.All(file => File.Exists(Path.Combine(folder, file)));

    public static PlaceFinder Load(string folder) => new(CityList.Read(folder));

    // Changes with the lists and the rules.
    public static string GetVersion(string folder) => string.Join('-', CityList.Files
        .Select(file => File.GetLastWriteTimeUtc(Path.Combine(folder, file)).Ticks)
        .Prepend(RulesVersion));

    public Place? FindNearest(double latitude, double longitude) =>
        _cities.FindWithin(MaxDistance, latitude, longitude)
            .OrderBy(entry => GetRank(entry.City, entry.Distance))
            .Select(entry => entry.City.Place)
            .FirstOrDefault();

    // The list has districts such as "Paris 16 Passy" as cities, but people look for "Paris".
    private static IEnumerable<City> RemoveParts(City[] cities)
    {
        var grid = new CityGrid(cities);
        var parts = cities
            .Where(city => city.Population >= LargeCity)
            .SelectMany(city => grid.FindWithin(city.Radius, city.Latitude, city.Longitude)
                .Select(entry => entry.City)
                .Where(city.HasPart))
            .ToHashSet(ReferenceEqualityComparer.Instance);
        return cities.Where(city => !parts.Contains(city));
    }

    // Inside a city, the lowest share of the way to its edge wins, from -1 to 0. Outside, the distance to the edge does.
    private static double GetRank(City city, double distance) =>
        distance < city.Radius ? (distance / city.Radius) - 1 : distance - city.Radius;
}
