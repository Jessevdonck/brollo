using Brollo.Embeddings;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Faces;

// The model divides an image into a grid of cells, and looks for the middle of a face in every cell.
public sealed class FaceDetector(string modelPath) : IDisposable
{
    private const int InputSize = 192;
    private const int Columns = 48;
    private const float CellSize = (float)InputSize / Columns;

    // For every cell: the middle and size of the face, and then six points.
    private const int ValuesPerCell = 16;

    // The last two points are the ears, which the encoder does not use.
    private const int PointCount = 4;

    // Lower scores also find buildings and round objects.
    private const float MinScore = 0.65f;
    private const float MaxOverlap = 0.3f;

    // The model misses small faces, so it also looks at parts of larger versions of the image.
    private static readonly int[] ImageSizes = [InputSize, 295, 738];

    private readonly InferenceSession _session = OnnxModel.Load(modelPath);

    // Returns the faces with the highest score first.
    public IReadOnlyList<DetectedFace> Detect(RgbImage image) =>
        RemoveDuplicates(ImageSizes.SelectMany(size => Detect(image, size)));

    public void Dispose() => _session.Dispose();

    private IEnumerable<DetectedFace> Detect(RgbImage image, int size)
    {
        var scale = (float)size / Math.Max(image.Width, image.Height);
        var scaled = image.Resize(
            Math.Max(1, (int)Math.Round(image.Width * scale)), Math.Max(1, (int)Math.Round(image.Height * scale)));
        return ImageTile.Cover(scaled.Width, scaled.Height, InputSize)
            .SelectMany(tile => Detect(scaled, tile))
            .Select(face => face.Scale(1 / scale));
    }

    private IEnumerable<DetectedFace> Detect(RgbImage image, ImageTile tile)
    {
        using var input = OrtValue.CreateTensorValueFromMemory(ToInput(image, tile), [1, InputSize, InputSize, 3]);
        using var runOptions = new RunOptions();
        using var outputs = _session.Run(runOptions, ["image"], [input], ["regions", "scores"]);
        return ReadFaces(tile, outputs[0].GetTensorDataAsSpan<float>(), outputs[1].GetTensorDataAsSpan<float>())
            .Where(face => !tile.CutsOff(face, image.Width, image.Height));
    }

    // The model expects values from -1 to 1. Everything outside the image is black.
    private static float[] ToInput(RgbImage image, ImageTile tile)
    {
        var values = new float[InputSize * InputSize * 3];
        Array.Fill(values, -1);
        var width = Math.Min(InputSize, image.Width - tile.X);
        var height = Math.Min(InputSize, image.Height - tile.Y);
        for (var y = 0; y < height; y++)
        {
            var start = (((tile.Y + y) * image.Width) + tile.X) * 3;
            for (var i = 0; i < width * 3; i++)
            {
                values[(y * InputSize * 3) + i] = (image.Pixels[start + i] / 127.5f) - 1;
            }
        }

        return values;
    }

    private static List<DetectedFace> ReadFaces(
        ImageTile tile, ReadOnlySpan<float> regions, ReadOnlySpan<float> scores)
    {
        var faces = new List<DetectedFace>();
        for (var i = 0; i < scores.Length; i++)
        {
            if (scores[i] < MinScore)
            {
                continue;
            }

            // Positions are relative to the middle of the cell.
            var region = regions.Slice(i * ValuesPerCell, ValuesPerCell);
            var cellX = tile.X + (((i % Columns) + 0.5f) * CellSize);
            var cellY = tile.Y + (((i / Columns) + 0.5f) * CellSize);
            var points = new FacePoint[PointCount];
            for (var point = 0; point < points.Length; point++)
            {
                points[point] = new FacePoint(cellX + region[4 + (point * 2)], cellY + region[5 + (point * 2)]);
            }

            float width = region[2], height = region[3];
            faces.Add(new DetectedFace(
                cellX + region[0] - (width / 2),
                cellY + region[1] - (height / 2),
                width,
                height,
                scores[i],
                points));
        }

        return faces;
    }

    private static List<DetectedFace> RemoveDuplicates(IEnumerable<DetectedFace> faces)
    {
        var unique = new List<DetectedFace>();
        foreach (var face in faces.OrderByDescending(face => face.Score))
        {
            if (unique.TrueForAll(other => other.Overlap(face) < MaxOverlap))
            {
                unique.Add(face);
            }
        }

        return unique;
    }
}
