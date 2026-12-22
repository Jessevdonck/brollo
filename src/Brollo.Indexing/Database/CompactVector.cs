using System.Numerics.Tensors;

namespace Brollo.Indexing.Database;

internal static class CompactVector
{
    public static byte[] ToBytes(float[] vector)
    {
        var largest = Math.Abs(TensorPrimitives.MaxMagnitude(vector));
        var scale = largest > 0 ? sbyte.MaxValue / largest : 0;
        return [.. vector.Select(value => unchecked((byte)(sbyte)MathF.Round(value * scale)))];
    }

    // The scale is not stored: embeddings have length 1, so normalizing restores it.
    public static float[] FromBytes(byte[] bytes)
    {
        var vector = Array.ConvertAll(bytes, value => (float)unchecked((sbyte)value));
        var length = TensorPrimitives.Norm(vector);
        if (length > 0)
        {
            TensorPrimitives.Divide(vector, length, vector);
        }

        return vector;
    }
}
