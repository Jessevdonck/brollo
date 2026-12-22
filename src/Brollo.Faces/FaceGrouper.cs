namespace Brollo.Faces;

// Compares faces with the average face of every person, and not with all other faces.
public sealed class FaceGrouper
{
    // Different people usually stay below 0.3. A higher limit splits one person into more groups, which is easier to
    // repair than two people in one group.
    public const float MinSimilarity = 0.4f;

    private readonly List<PersonGroup> _groups = [];
    private readonly CenterList _centers = new();
    private readonly HashSet<int> _merged = [];

    private FaceGrouper(IEnumerable<PersonGroup> people)
    {
        foreach (var person in people)
        {
            _groups.Add(person);
            _centers.Add(person.GetCenter());
        }
    }

    // Adds every face to the most similar person, or makes a new person. Clear faces should come first, because they
    // decide what a new person looks like.
    public static IReadOnlyList<PersonGroup> Group(
        IEnumerable<PersonGroup> people,
        IEnumerable<FaceEmbedding> faces,
        CancellationToken cancellationToken = default)
    {
        var grouper = new FaceGrouper(people);
        foreach (var face in faces)
        {
            cancellationToken.ThrowIfCancellationRequested();
            grouper.Add(face);
        }

        grouper.MergeSimilar(cancellationToken);
        return [.. grouper._groups.Where((_, index) => !grouper._merged.Contains(index))];
    }

    private void Add(FaceEmbedding face)
    {
        var person = _centers.FindMostSimilar(face.Embedding, MinSimilarity, _ => true);
        if (person < 0)
        {
            var group = new PersonGroup(id: null, isConfirmed: false);
            group.AddNewFace(face);
            _groups.Add(group);
            _centers.Add(group.GetCenter());
            return;
        }

        _groups[person].AddNewFace(face);
        _centers[person] = _groups[person].GetCenter();
    }

    // Groups can grow towards each other when they get more faces. Confirmed people are never merged with each other,
    // because the user said that they are different.
    private void MergeSimilar(CancellationToken cancellationToken)
    {
        var changed = Enumerable.Range(0, _groups.Count)
            .Where(index => _groups[index].NewFaces.Count > 0)
            .OrderByDescending(index => _groups[index].FaceCount);
        foreach (var index in changed.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_merged.Contains(index))
            {
                continue;
            }

            var other = _centers.FindMostSimilar(
                _centers[index],
                MinSimilarity,
                candidate => candidate != index
                    && !_merged.Contains(candidate)
                    && !(_groups[candidate].IsConfirmed && _groups[index].IsConfirmed));
            if (other >= 0)
            {
                Merge(index, other);
            }
        }
    }

    private void Merge(int first, int second)
    {
        var (keep, remove) = IsBefore(_groups[first], _groups[second]) ? (first, second) : (second, first);
        _groups[keep].Merge(_groups[remove]);
        _centers[keep] = _groups[keep].GetCenter();
        _merged.Add(remove);
    }

    private static bool IsBefore(PersonGroup first, PersonGroup second) =>
        first.IsConfirmed != second.IsConfirmed ? first.IsConfirmed : first.FaceCount >= second.FaceCount;
}
