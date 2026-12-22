namespace Brollo.Places.Tests;

public sealed class PlaceFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData(51.05, 3.72, "Ghent")]
    [InlineData(51.2, 3.3, "Bruges")]
    [InlineData(0, -30, null)]
    public void The_nearest_city_is_found(double latitude, double longitude, string? expected) =>
        Assert.Equal(expected, Find(latitude, longitude, ("Ghent", 51.0536, 3.7253), ("Bruges", 51.2089, 3.2242)));

    [Theory]
    [InlineData(-16.8, 179.9, -16.8, -179.9)]
    [InlineData(-16.8, -179.9, -16.8, 179.9)]
    [InlineData(-16.8, 180, -16.8, -180)]
    [InlineData(78.2, 15.6, 78.2, 17.5)]
    [InlineData(89.8, 0, 89.8, 90)]
    [InlineData(-0.1, -0.1, 0.1, 0.1)]
    public void A_city_nearby_is_found_everywhere(
        double latitude, double longitude, double cityLatitude, double cityLongitude) =>
        Assert.Equal("Here", Find(latitude, longitude, ("Here", cityLatitude, cityLongitude)));

    [Theory]
    [InlineData(48.8584, 2.2945, "Paris")]
    [InlineData(48.8637, 2.2769, "Paris")]
    [InlineData(48.8352, 2.2410, "Boulogne-Billancourt")]
    [InlineData(48.70, 2.10, "Orsay")]
    public void A_large_city_includes_its_districts_but_not_the_towns_around_it(
        double latitude, double longitude, string expected)
    {
        var finder = new PlaceFinder(
        [
            Create("Paris", 48.8534, 2.3488, 2_138_551, "75"),
            Create("Paris 16 Passy", 48.8637, 2.2769, 159_386, "75"),
            Create("Boulogne-Billancourt", 48.8352, 2.2410, 108_782, "92"),
            Create("Orsay", 48.6993, 2.1875, 16_000, "91"),
        ]);

        Assert.Equal(expected, finder.FindNearest(latitude, longitude)?.City);
    }

    [Fact]
    public void A_city_that_covers_several_districts_includes_all_of_them()
    {
        var finder = new PlaceFinder(
            [Create("Prague", 50.0880, 14.4208, 1_165_581, ""), Create("Mal\u00e1 Strana", 50.0876, 14.4042, 6_350, "1")]);

        Assert.Equal("Prague", finder.FindNearest(50.0876, 14.4042)?.City);
    }

    [Fact]
    public void The_lists_of_cities_regions_and_countries_are_combined()
    {
        Assert.False(PlaceFinder.CanLoad(_root));
        Write("countryInfo.txt", "#ISO\tISO3\tISO-Numeric\tfips\tCountry", "BE\tBEL\t056\tBE\tBelgium");
        Write("admin1CodesASCII.txt", "BE.VLG\tFlanders\tFlanders\t3337388");
        Write(
            "cities1000.txt",
            Row("Gent", "51.05", "3.7253", "PPLA2", "BE", "VLG"),
            Row("Old Town", "51.0536", "3.7253", "PPLX", "BE", "VLG"),
            Row("Pristina", "42.67", "21.17", "PPLC", "XK", "00"));

        Assert.True(PlaceFinder.CanLoad(_root));
        var version = PlaceFinder.GetVersion(_root);
        Assert.Equal(version, PlaceFinder.GetVersion(_root));
        File.SetLastWriteTimeUtc(Path.Combine(_root, "cities1000.txt"), new DateTime(2020, 1, 1));
        Assert.NotEqual(version, PlaceFinder.GetVersion(_root));
        var finder = PlaceFinder.Load(_root);
        Assert.Equal(new Place(1, "Gent", "Flanders", "Belgium", "Gand,Ghent"), finder.FindNearest(51.0536, 3.7253));
        Assert.Equal(new Place(1, "Pristina", null, "XK", "Gand,Ghent"), finder.FindNearest(42.6, 21.1));
    }

    [Theory]
    [InlineData("cities1000.txt", "<html>Not found</html>")]
    [InlineData("cities1000.txt", "1\tGent\tGent\t\tnorth\teast\tP\tPPL\tBE\t\tVLG\t\t\t\t1000")]
    [InlineData("countryInfo.txt", "<html>Not found</html>")]
    public void A_file_with_something_else_is_named_in_the_error(string file, string content)
    {
        Write("countryInfo.txt", "BE\tBEL\t056\tBE\tBelgium");
        Write("admin1CodesASCII.txt", "BE.VLG\tFlanders\tFlanders\t3337388");
        Write("cities1000.txt", Row("Gent", "51.05", "3.7253", "PPLA2", "BE", "VLG"));
        Write(file, content);

        var exception = Assert.Throws<PlaceListException>(() => PlaceFinder.Load(_root));

        Assert.Contains(file, exception.Message);
        Assert.Contains("docs/optional-features.md", exception.Message);
    }

    private static City Create(string name, double latitude, double longitude, int population, string district) =>
        new(latitude, longitude, population, "R", district, new Place(1, name, null, "Country"));

    private static string? Find(
        double latitude, double longitude, params (string Name, double Latitude, double Longitude)[] cities) =>
        new PlaceFinder(cities.Select(city => new City(
            city.Latitude, city.Longitude, 1000, "R", "D", new Place(1, city.Name, null, "Country")))).FindNearest(latitude, longitude)?.City;

    private static string Row(
        string name, string latitude, string longitude, string kind, string country, string region) =>
        string.Join('\t', "1", name, name, "Gand,Ghent", latitude, longitude, "P", kind, country, "", region, "", "", "", "1000");

    private void Write(string name, params string[] lines) => File.WriteAllLines(Path.Combine(_root, name), lines);
}
