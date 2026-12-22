namespace Brollo.Places;

public sealed class PlaceListException(string path)
    : Exception($"Places can't be found, because {path} is not a list of GeoNames. Download it again, see docs/optional-features.md.");
