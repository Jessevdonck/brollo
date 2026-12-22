namespace Brollo.Indexing.Places;

// The place is the one of its own position, not an estimate.
internal sealed record DatedFile(long Id, DateTime TakenAt, bool HasPosition, long? PlaceId);
