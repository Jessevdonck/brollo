namespace Brollo.Places;

// The region and district are codes. A large city can cover several districts and then has none itself.
internal sealed record City(
    double Latitude, double Longitude, int Population, string Region, string District, Place Place)
{
    private const double PeoplePerSquareKilometer = 4000;

    // Only the center is known, so this estimates in kilometers how far the city reaches.
    public double Radius { get; } = Math.Sqrt(Population / PeoplePerSquareKilometer / Math.PI);

    public bool HasPart(City other) =>
        other.Population < Population
        && other.Region == Region
        && (District.Length == 0 || other.District == District);
}
