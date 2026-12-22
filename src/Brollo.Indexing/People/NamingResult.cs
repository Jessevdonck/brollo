namespace Brollo.Indexing.People;

// The id belongs to the person that has the name now, or to the one that already had it.
public sealed record NamingResult(NamingStatus Status, long PersonId);
