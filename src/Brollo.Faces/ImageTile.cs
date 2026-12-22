namespace Brollo.Faces;

// A square part of an image. It can stick out when the image is smaller.
internal readonly record struct ImageTile(int X, int Y, int Size)
{
    // Tiles overlap, so a face on the edge of one tile is complete in another.
    private const double MinOverlap = 0.23;
    private const double Margin = 0.01;

    public static IEnumerable<ImageTile> Cover(int width, int height, int size) =>
        from x in Spread(width, size)
        from y in Spread(height, size)
        select new ImageTile(x, y, size);

    // Another tile has the complete face, unless the image itself ends there.
    public bool CutsOff(DetectedFace face, int imageWidth, int imageHeight)
    {
        var margin = Size * Margin;
        return (X > 0 && face.X < X + margin)
            || (Y > 0 && face.Y < Y + margin)
            || (X + Size < imageWidth && face.X + face.Width > X + Size - margin)
            || (Y + Size < imageHeight && face.Y + face.Height > Y + Size - margin);
    }

    private static IEnumerable<int> Spread(int length, int size)
    {
        var room = Math.Max(0, length - size);
        var steps = (int)Math.Ceiling(room / (size * (1 - MinOverlap)));
        return Enumerable.Range(0, steps + 1).Select(step => steps == 0 ? 0 : room * step / steps);
    }
}
