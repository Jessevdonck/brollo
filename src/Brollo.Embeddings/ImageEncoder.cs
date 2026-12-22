using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

public sealed class ImageEncoder : IImageEncoder
{
    private readonly InferenceSession _session;

    public ImageEncoder(string modelPath, SessionOptions? options = null) =>
        _session = OnnxModel.Load(modelPath, options);

    public static ImageEncoder CreateOnGpu(string modelPath)
    {
        using var options = GpuSession.CreateOptions();
        return new ImageEncoder(modelPath, options);
    }

    public float[][] Embed(IReadOnlyList<float[]> images) =>
        EmbeddingSession.Run(
            _session,
            "pixel_values",
            images,
            [3, ImagePreprocessor.Size, ImagePreprocessor.Size]);

    public void Dispose() => _session.Dispose();
}
