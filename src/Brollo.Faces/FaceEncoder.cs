using System.Numerics.Tensors;
using Brollo.Embeddings;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Faces;

// Turns a face into numbers that are similar for photos of the same person.
public sealed class FaceEncoder(string modelPath) : IDisposable
{
    private const int InputSize = 112;

    // Where the model expects the points of DetectedFace.
    private static readonly FacePoint[] ExpectedPoints =
    [
        new(38.2946f, 51.6963f), new(73.5318f, 51.5014f), new(56.0252f, 71.7366f),
        new(56.1396f, 92.2848f),
    ];

    private readonly InferenceSession _session = OnnxModel.Load(modelPath);

    public float[] Embed(RgbImage image, DetectedFace face)
    {
        var pixels = ImageSampler.Sample(
            image, InputSize, InputSize, Similarity.Fit(ExpectedPoints, face.Points));

        using var input = OrtValue.CreateTensorValueFromMemory(ToInput(pixels), [1, 3, InputSize, InputSize]);
        using var runOptions = new RunOptions();
        using var outputs = _session.Run(runOptions, _session.InputNames, [input], _session.OutputNames);

        var embedding = outputs[0].GetTensorDataAsSpan<float>().ToArray();
        TensorPrimitives.Divide(embedding, TensorPrimitives.Norm(embedding), embedding);
        return embedding;
    }

    public void Dispose() => _session.Dispose();

    private static float[] ToInput(byte[] rgb)
    {
        const int channelSize = InputSize * InputSize;
        var values = new float[3 * channelSize];
        for (var i = 0; i < channelSize; i++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                values[(channel * channelSize) + i] = (rgb[(i * 3) + channel] / 127.5f) - 1;
            }
        }

        return values;
    }
}
