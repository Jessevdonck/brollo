using System.Numerics.Tensors;
using Brollo.Indexing.Media;
using Brollo.Video;

namespace Brollo.Indexing.Scanning;

// Camera shake changes the pixels but not the meaning, so frames that mean nearly the same are left out.
internal sealed class FrameSelector
{
    private const float NearlyEqual = 0.95f;

    private readonly List<FrameEmbedding> _selected = [];

    public IReadOnlyList<FrameEmbedding> Selected => _selected;

    public void Add(TimeSpan timestamp, float[] embedding)
    {
        if (_selected.Count == 0
            || timestamp - _selected[^1].Timestamp >= FrameSampler.LongestGap
            || TensorPrimitives.Dot(embedding, _selected[^1].Embedding) < NearlyEqual)
        {
            _selected.Add(new FrameEmbedding(timestamp, embedding));
        }
    }
}
