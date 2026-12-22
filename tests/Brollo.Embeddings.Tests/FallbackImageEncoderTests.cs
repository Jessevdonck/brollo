using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.ML.OnnxRuntime;

namespace Brollo.Embeddings.Tests;

public sealed class FallbackImageEncoderTests
{
    private static readonly float[][] Images = [[1f], [2f]];

    [Fact]
    public void The_CPU_is_not_loaded_while_the_GPU_works()
    {
        using var gpu = new FakeEncoder(10);
        using var encoder = Create(() => gpu, () => throw new InvalidOperationException("The CPU was loaded."));

        Assert.Equal([[10f], [20f]], encoder.Embed(Images));
        Assert.Equal([[10f], [20f]], encoder.Embed(Images));
    }

    [Fact]
    public void The_CPU_takes_over_when_the_GPU_cannot_load_the_model()
    {
        using var cpu = new FakeEncoder(1);
        using var encoder = Create(() => throw OnnxError(), () => cpu);

        Assert.Equal(Images, encoder.Embed(Images));
    }

    [Fact]
    public void The_CPU_repeats_a_batch_that_failed_on_the_GPU_and_does_the_rest()
    {
        using var gpu = new FakeEncoder(10);
        using var cpu = new FakeEncoder(1);
        using var encoder = Create(() => gpu, () => cpu);
        encoder.Embed(Images);
        gpu.Error = OnnxError();

        Assert.Equal(Images, encoder.Embed(Images));
        Assert.True(gpu.IsDisposed);

        gpu.Error = null;
        Assert.Equal(Images, encoder.Embed(Images));
    }

    [Fact]
    public void An_error_on_the_CPU_is_not_hidden()
    {
        using var cpu = new FakeEncoder(1) { Error = OnnxError() };
        using var encoder = Create(() => throw OnnxError(), () => cpu);

        Assert.Throws<OnnxRuntimeException>(() => encoder.Embed(Images));
    }

    private static FallbackImageEncoder Create(Func<IImageEncoder> gpu, Func<IImageEncoder> cpu) =>
        new(gpu, cpu, NullLogger.Instance);

    // Its constructor is internal, so a broken model makes a real one.
    private static OnnxRuntimeException OnnxError() =>
        Assert.Throws<OnnxRuntimeException>(() => new InferenceSession([1, 2, 3]));

    private sealed class FakeEncoder(float factor) : IImageEncoder
    {
        public Exception? Error { get; set; }

        public bool IsDisposed { get; private set; }

        public float[][] Embed(IReadOnlyList<float[]> images) =>
            Error is null ? [.. images.Select(image => new[] { image[0] * factor })] : throw Error;

        public void Dispose() => IsDisposed = true;
    }
}
