namespace Brollo.Faces;

// All positions are in pixels of the image. The points are the left eye, right eye, nose and mouth, as seen in the
// image.
public sealed record DetectedFace(
    float X, float Y, float Width, float Height, float Score, IReadOnlyList<FacePoint> Points)
{
    public float Overlap(DetectedFace other)
    {
        var width = Math.Min(X + Width, other.X + other.Width) - Math.Max(X, other.X);
        var height = Math.Min(Y + Height, other.Y + other.Height) - Math.Max(Y, other.Y);
        if (width <= 0 || height <= 0)
        {
            return 0;
        }

        var shared = width * height;
        return shared / ((Width * Height) + (other.Width * other.Height) - shared);
    }

    internal DetectedFace Scale(float factor) => new(
        X * factor,
        Y * factor,
        Width * factor,
        Height * factor,
        Score,
        [.. Points.Select(point => new FacePoint(point.X * factor, point.Y * factor))]);
}
