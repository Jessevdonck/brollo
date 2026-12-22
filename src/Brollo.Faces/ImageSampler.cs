namespace Brollo.Faces;

internal static class ImageSampler
{
    private const int MaxSteps = 8;

    // Makes a new image. The transform tells where every new pixel comes from. Pixels outside the image are black.
    public static byte[] Sample(RgbImage image, int width, int height, Similarity toImage)
    {
        // One new pixel can cover several old ones. Reading only one of those would make the result noisy.
        var scale = Math.Sqrt((toImage.A * toImage.A) + (toImage.B * toImage.B));
        var steps = Math.Clamp((int)Math.Ceiling(scale), 1, MaxSteps);
        var result = new byte[width * height * 3];
        Span<double> sum = stackalloc double[3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                sum.Clear();
                for (var step = 0; step < steps * steps; step++)
                {
                    var (sourceX, sourceY) = toImage.Apply(
                        x + Offset(step % steps, steps), y + Offset(step / steps, steps));
                    AddPixel(image, sourceX, sourceY, sum);
                }

                for (var channel = 0; channel < 3; channel++)
                {
                    result[(((y * width) + x) * 3) + channel] = (byte)Math.Round(sum[channel] / (steps * steps));
                }
            }
        }

        return result;
    }

    // Spreads the steps evenly around the middle of the pixel.
    private static double Offset(int step, int steps) => ((step + 0.5) / steps) - 0.5;

    private static void AddPixel(RgbImage image, double x, double y, Span<double> sum)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        double right = x - left, bottom = y - top;
        for (var channel = 0; channel < 3; channel++)
        {
            sum[channel] += ((1 - right) * (1 - bottom) * Read(image, left, top, channel))
                + (right * (1 - bottom) * Read(image, left + 1, top, channel))
                + ((1 - right) * bottom * Read(image, left, top + 1, channel))
                + (right * bottom * Read(image, left + 1, top + 1, channel));
        }
    }

    private static byte Read(RgbImage image, int x, int y, int channel) =>
        x >= 0 && y >= 0 && x < image.Width && y < image.Height
            ? image.Pixels[(((y * image.Width) + x) * 3) + channel]
            : (byte)0;
}
