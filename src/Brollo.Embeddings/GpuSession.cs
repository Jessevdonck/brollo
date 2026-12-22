using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings;

internal static class GpuSession
{
    public static SessionOptions CreateOptions()
    {
        // DirectML does not support memory patterns or parallel execution.
        var options = new SessionOptions
        {
            EnableMemoryPattern = false,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,

            // Otherwise it warns that small parts of the model run on the CPU, which is normal.
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        };
        try
        {
            // Laptops often have two GPUs. This picks the fast one.
            options.AppendExecutionProvider("DML", new Dictionary<string, string>
            {
                ["performance_preference"] = "high_performance",
                ["device_filter"] = "gpu",
            });
            return options;
        }
        catch
        {
            options.Dispose();
            throw;
        }
    }
}
