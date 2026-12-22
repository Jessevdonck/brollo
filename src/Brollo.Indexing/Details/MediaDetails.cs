using Brollo.Indexing.Places;

namespace Brollo.Indexing.Details;

// The time is the local time where the photo or video was made. Without its own date, it is the date of the file.
public sealed record MediaDetails(DateTime TakenAt, GeoPosition? Position, bool HasOwnDate = true);
