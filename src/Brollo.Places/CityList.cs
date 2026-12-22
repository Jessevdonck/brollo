using System.Globalization;

namespace Brollo.Places;

// Reads the files of GeoNames. Their columns are described at https://download.geonames.org/export/dump/readme.txt.
internal static class CityList
{
    public static readonly string[] Files = [CityFile, RegionFile, CountryFile];

    private const string CityFile = "cities1000.txt";
    private const string RegionFile = "admin1CodesASCII.txt";
    private const string CountryFile = "countryInfo.txt";

    // Parts of a city, and places that no longer exist.
    private static readonly string[] LeftOut = ["PPLX", "PPLH", "PPLCH", "PPLQ", "PPLW"];

    public static IEnumerable<City> Read(string folder)
    {
        var countries = ReadNames(Path.Combine(folder, CountryFile), nameColumn: 4);
        var regions = ReadNames(Path.Combine(folder, RegionFile), nameColumn: 1);
        var path = Path.Combine(folder, CityFile);
        return ReadRows(path, minColumns: 15)
            .Where(row => !LeftOut.Contains(row[7]))
            .Select(row => ReadCity(row, countries, regions) ?? throw new PlaceListException(path));
    }

    private static City? ReadCity(
        string[] row, Dictionary<string, string> countries, Dictionary<string, string> regions)
    {
        if (!long.TryParse(row[0], CultureInfo.InvariantCulture, out var id)
            || !double.TryParse(row[4], CultureInfo.InvariantCulture, out var latitude)
            || !double.TryParse(row[5], CultureInfo.InvariantCulture, out var longitude)
            || !int.TryParse(row[14], CultureInfo.InvariantCulture, out var population))
        {
            return null;
        }

        var country = countries.GetValueOrDefault(row[8], row[8]);
        var region = $"{row[8]}.{row[10]}";
        var place = new Place(id, row[1], regions.GetValueOrDefault(region), country, row[3]);
        return new City(latitude, longitude, population, region, row[11], place);
    }

    private static Dictionary<string, string> ReadNames(string path, int nameColumn)
    {
        var names = new Dictionary<string, string>();
        foreach (var row in ReadRows(path, nameColumn + 1))
        {
            names[row[0]] = row[nameColumn];
        }

        return names;
    }

    private static IEnumerable<string[]> ReadRows(string path, int minColumns) =>
        File.ReadLines(path)
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split('\t'))
            .Select(row => row.Length >= minColumns ? row : throw new PlaceListException(path));
}
