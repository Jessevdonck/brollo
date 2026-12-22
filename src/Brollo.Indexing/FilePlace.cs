using Brollo.Places;

namespace Brollo.Indexing;

// An estimated place comes from another photo of the same day.
public sealed record FilePlace(Place Place, bool IsEstimated);
