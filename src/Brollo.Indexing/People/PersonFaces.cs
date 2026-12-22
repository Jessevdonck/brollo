namespace Brollo.Indexing.People;

// The total also counts the faces that are not in the list.
public sealed record PersonFaces(int Total, IReadOnlyList<PersonFace> Faces);
