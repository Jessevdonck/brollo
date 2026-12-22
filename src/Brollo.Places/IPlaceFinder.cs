namespace Brollo.Places;

public interface IPlaceFinder
{
    // Returns null when there is no city nearby, such as at sea.
    Place? FindNearest(double latitude, double longitude);
}
