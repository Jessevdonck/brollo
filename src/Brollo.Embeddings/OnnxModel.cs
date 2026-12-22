using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

public static class OnnxModel
{
    // ONNX Runtime collects usage data for Microsoft unless it is told not to.
    static OnnxModel() => OrtEnv.Instance().DisableTelemetryEvents();

    public static InferenceSession Load(string path, SessionOptions? options = null)
    {
        if (options is not null)
        {
            return new InferenceSession(path, options);
        }

        using var defaults = new SessionOptions();
        return new InferenceSession(path, defaults);
    }
}
