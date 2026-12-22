namespace Brollo.Faces;

// Moves, turns and scales points: x' = A * x - B * y + X and y' = B * x + A * y + Y.
internal readonly record struct Similarity(double A, double B, double X, double Y)
{
    // The transform with the smallest squared distance between the moved points and their targets.
    public static Similarity Fit(IReadOnlyList<FacePoint> from, IReadOnlyList<FacePoint> to)
    {
        double fromX = from.Average(p => p.X), fromY = from.Average(p => p.Y);
        double toX = to.Average(p => p.X), toY = to.Average(p => p.Y);
        double dot = 0, cross = 0, spread = 0;
        for (var i = 0; i < from.Count; i++)
        {
            double x = from[i].X - fromX, y = from[i].Y - fromY;
            double targetX = to[i].X - toX, targetY = to[i].Y - toY;
            dot += (x * targetX) + (y * targetY);
            cross += (x * targetY) - (y * targetX);
            spread += (x * x) + (y * y);
        }

        // All points in the same place can't be turned or scaled.
        double a = spread > 0 ? dot / spread : 0, b = spread > 0 ? cross / spread : 0;
        return new Similarity(a, b, toX - (a * fromX) + (b * fromY), toY - (b * fromX) - (a * fromY));
    }

    public (double X, double Y) Apply(double x, double y) => ((A * x) - (B * y) + X, (B * x) + (A * y) + Y);
}
