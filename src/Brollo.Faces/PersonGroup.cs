using System.Numerics.Tensors;

namespace Brollo.Faces;

// Faces that are probably of the same person. New groups have no id yet.
public sealed class PersonGroup(long? id, bool isConfirmed)
{
    private readonly List<long> _newFaces = [];
    private readonly List<long> _mergedIds = [];
    private float[] _sum = [];

    public long? Id => id;

    // Confirmed by the user.
    public bool IsConfirmed => isConfirmed;

    public int FaceCount { get; private set; }

    public IReadOnlyList<long> NewFaces => _newFaces;

    // Known people that turned out to be this person.
    public IReadOnlyList<long> MergedIds => _mergedIds;

    public void AddKnownFace(float[] embedding)
    {
        if (_sum.Length == 0)
        {
            _sum = new float[embedding.Length];
        }

        TensorPrimitives.Add(_sum, embedding, _sum);
        FaceCount++;
    }

    internal void AddNewFace(FaceEmbedding face)
    {
        AddKnownFace(face.Embedding);
        _newFaces.Add(face.FaceId);
    }

    internal void Merge(PersonGroup other)
    {
        TensorPrimitives.Add(_sum, other._sum, _sum);
        FaceCount += other.FaceCount;
        _newFaces.AddRange(other._newFaces);
        _mergedIds.AddRange(other._mergedIds);
        if (other.Id is { } otherId)
        {
            _mergedIds.Add(otherId);
        }
    }

    // The direction of the average face.
    internal float[] GetCenter()
    {
        var center = new float[_sum.Length];
        var length = TensorPrimitives.Norm(_sum);
        if (length > 0)
        {
            TensorPrimitives.Divide(_sum, length, center);
        }

        return center;
    }
}
