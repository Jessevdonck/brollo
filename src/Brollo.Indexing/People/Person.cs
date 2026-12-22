namespace Brollo.Indexing.People;

// Has no name until the user gives one. The cover is the clearest face.
public sealed record Person(long Id, string? Name, int FileCount, long CoverFaceId);
