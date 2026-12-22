using System.Numerics.Tensors;

namespace Brollo.Faces;

// Keeps all centers in one block of memory, which makes comparing with every group much faster.
internal sealed class CenterList
{
    private const int GroupsPerTask = 2048;

    private readonly Lock _lock = new();
    private float[] _values = [];
    private int _size;
    private int _count;

    public void Add(float[] center)
    {
        _size = center.Length;
        if (_values.Length < (_count + 1) * _size)
        {
            Array.Resize(ref _values, Math.Max(16, _count * 2) * _size);
        }

        _count++;
        this[_count - 1] = center;
    }

    public float[] this[int index]
    {
        get => _values.AsSpan(index * _size, _size).ToArray();
        set => value.CopyTo(_values, index * _size);
    }

    // Returns -1 when no allowed center is similar enough.
    public int FindMostSimilar(float[] embedding, float minSimilarity, Func<int, bool> isAllowed)
    {
        var (best, highest) = (-1, minSimilarity);
        var tasks = (_count + GroupsPerTask - 1) / GroupsPerTask;
        Parallel.For(0, tasks, task =>
        {
            var (index, similarity) = Search(
                embedding, minSimilarity, isAllowed, task * GroupsPerTask, Math.Min(_count, (task + 1) * GroupsPerTask));
            lock (_lock)
            {
                if (index >= 0 && (best < 0 || similarity > highest || (similarity == highest && index < best)))
                {
                    (best, highest) = (index, similarity);
                }
            }
        });
        return best;
    }

    private (int Index, float Similarity) Search(
        float[] embedding, float minSimilarity, Func<int, bool> isAllowed, int start, int end)
    {
        var (best, highest) = (-1, minSimilarity);
        for (var i = start; i < end; i++)
        {
            var similarity = TensorPrimitives.Dot(_values.AsSpan(i * _size, _size), embedding);
            if (similarity > highest && isAllowed(i))
            {
                (best, highest) = (i, similarity);
            }
        }

        return (best, highest);
    }
}
