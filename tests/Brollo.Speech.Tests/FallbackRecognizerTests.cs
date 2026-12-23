namespace Brollo.Speech.Tests;

public sealed class FallbackRecognizerTests
{
    private static readonly RecognizedText Hello = new(TimeSpan.Zero, TimeSpan.FromSeconds(1), "Hello", 0.9f);

    private readonly List<bool> _started = [];
    private readonly List<string> _reasons = [];
    private readonly FakeClock _clock = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Speech_continues_on_the_cpu_when_the_graphics_card_fails()
    {
        using var recognizer = Create(useGpu: true, fails: useGpu => useGpu);

        Assert.Equal([Hello], recognizer.Recognize([1], Cancellation));
        Assert.Equal([Hello], recognizer.Recognize([1], Cancellation));

        Assert.Equal([true, false], _started);
        Assert.Equal(["out of memory"], _reasons);
    }

    [Fact]
    public void The_graphics_card_is_tried_again_later()
    {
        using var recognizer = Create(useGpu: true, fails: _ => _started.Count == 1);
        recognizer.Recognize([1], Cancellation);

        _clock.Now += FallbackRecognizer.RetryDelay - TimeSpan.FromSeconds(1);
        recognizer.Recognize([1], Cancellation);
        Assert.Equal([true, false], _started);

        _clock.Now += TimeSpan.FromSeconds(1);
        recognizer.Recognize([1], Cancellation);
        recognizer.Recognize([1], Cancellation);
        Assert.Equal([true, false, true], _started);
    }

    [Fact]
    public void A_failure_on_the_cpu_is_reported_and_the_next_block_gets_a_new_process()
    {
        using var recognizer = Create(useGpu: false, fails: _ => _started.Count == 1);

        Assert.Throws<SpeechFailedException>(() => recognizer.Recognize([1], Cancellation));
        Assert.Equal([Hello], recognizer.Recognize([1], Cancellation));

        Assert.Equal([false, false], _started);
        Assert.Empty(_reasons);
    }

    private FallbackRecognizer Create(bool useGpu, Func<bool, bool> fails) =>
        new(
            gpu =>
            {
                _started.Add(gpu);
                return new FakeRecognizer(fails(gpu));
            },
            useGpu,
            _reasons.Add,
            _clock);

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeRecognizer(bool fails) : ISpeechRecognizer
    {
        public IEnumerable<RecognizedText> Recognize(float[] samples, CancellationToken cancellationToken) =>
            fails ? throw new SpeechFailedException("out of memory") : [Hello];

        public void Dispose()
        {
        }
    }
}
