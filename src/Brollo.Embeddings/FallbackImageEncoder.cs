using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

public sealed partial class FallbackImageEncoder(
    Func<IImageEncoder> createOnGpu, Func<IImageEncoder> createOnCpu, ILogger logger) : IImageEncoder
{
    // A GPU session can't be used by two threads at once.
    private readonly Lock _lock = new();
    private IImageEncoder? _current;
    private bool _gpuWorked;
    private bool _gpuFailed;

    public float[][] Embed(IReadOnlyList<float[]> images)
    {
        lock (_lock)
        {
            if (!_gpuFailed)
            {
                try
                {
                    return EmbedOnGpu(images);
                }
                catch (OnnxRuntimeException exception)
                {
                    // It can also fail later on, for example without enough memory or after a driver update.
                    _gpuFailed = true;
                    _current?.Dispose();
                    _current = null;
                    LogFallback(logger, exception.Message);
                }
            }

            _current ??= createOnCpu();
            return _current.Embed(images);
        }
    }

    public void Dispose() => _current?.Dispose();

    private float[][] EmbedOnGpu(IReadOnlyList<float[]> images)
    {
        _current ??= createOnGpu();
        var embeddings = _current.Embed(images);
        if (!_gpuWorked)
        {
            _gpuWorked = true;
            LogGpu(logger);
        }

        return embeddings;
    }

    [LoggerMessage(LogLevel.Information, "Photos are analyzed on the GPU.")]
    private static partial void LogGpu(ILogger logger);

    [LoggerMessage(
        LogLevel.Warning,
        "The GPU could not run the model, so this scan uses the CPU. "
        + "Models exported by an older version of Brollo must be exported again. {Reason}")]
    private static partial void LogFallback(ILogger logger, string reason);
}
