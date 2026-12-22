using Microsoft.Extensions.Logging;

namespace Brollo.Embeddings;

public sealed class ModelEmbedder : IMediaEmbedder, IDisposable
{
    private const string ImageEncoderFile = "image-encoder.onnx";

    // Loading a model takes seconds, and the image encoder is only needed when something changed.
    private readonly Lock _imageLock = new();
    private readonly Func<IImageEncoder> _createImageEncoder;
    private readonly Lazy<TextEncoder> _texts;
    private IImageEncoder? _images;

    public ModelEmbedder(string modelFolder, bool useGpu, ILogger<ModelEmbedder> logger)
    {
        if (!File.Exists(Path.Combine(modelFolder, ImageEncoderFile)))
        {
            throw new InvalidOperationException(
                $"No model found in '{Path.GetFullPath(modelFolder)}'. See \"Run from source\" in README.md to create it.");
        }

        var imageModel = Path.Combine(modelFolder, ImageEncoderFile);
        _createImageEncoder = () => useGpu && OperatingSystem.IsWindows()
            ? new FallbackImageEncoder(
                () => ImageEncoder.CreateOnGpu(imageModel), () => new ImageEncoder(imageModel), logger)
            : new ImageEncoder(imageModel);
        _texts = new(() => new TextEncoder(
            Path.Combine(modelFolder, "text-encoder.onnx"),
            new TextTokenizer(Path.Combine(modelFolder, "tokenizer.model"))));
    }

    public float[][] EmbedImages(float[][] images)
    {
        lock (_imageLock)
        {
            return (_images ??= _createImageEncoder()).Embed(images);
        }
    }

    public float[] EmbedText(string text) => _texts.Value.Embed(text);

    public void UnloadImageModel()
    {
        lock (_imageLock)
        {
            _images?.Dispose();
            _images = null;
        }
    }

    public void Dispose()
    {
        UnloadImageModel();
        if (_texts.IsValueCreated)
        {
            _texts.Value.Dispose();
        }
    }
}
