using System.Globalization;

namespace Brollo.Places;

// The city has the name that people there use, such as "Gent". The other names are separated by commas and also contain
// names in other languages.
public sealed record Place(long Id, string City, string? Region, string Country, string OtherNames = "")
{
    private const CompareOptions Comparison = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    // The city, the region and the country, such as "Flanders, Belgium" for the region.
    public IReadOnlyList<string> Labels => [.. WithArea(City), Country];

    // Accepts a label or only a name, such as "Ghent". Ignores the case and accents.
    public bool IsIn(string text)
    {
        var name = text.Trim();
        return name.Length > 0 && (IsSame(Country, name)
            || IsSame(Region, name)
            || WithArea(City).Any(label => IsSame(label, name))
            || OtherNames.Split(',').Prepend(City).Any(city => IsCity(city, name)));
    }

    private IEnumerable<string> WithArea(string city) => Region is null
        ? [$"{city}, {Country}"]
        : [$"{city}, {Region}, {Country}", $"{Region}, {Country}"];

    private bool IsCity(string city, string name) =>
        IsPrefix(city, name)
        && (IsSame(city, name)
            || IsSame($"{city}, {Country}", name)
            || IsSame($"{city}, {Region}, {Country}", name));

    private static bool IsPrefix(string city, string name) =>
        city.Length > 0 && CultureInfo.InvariantCulture.CompareInfo.IsPrefix(name, city, Comparison);

    private static bool IsSame(string? name, string text) =>
        CultureInfo.InvariantCulture.CompareInfo.Compare(name, text, Comparison) == 0;
}
