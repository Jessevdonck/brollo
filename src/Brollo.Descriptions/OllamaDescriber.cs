namespace Brollo.Descriptions;

public sealed class OllamaDescriber(HttpClient client, OllamaServer server, string model) : IVideoDescriber
{
    private const string Prompt =
        """
        These images are frames from one video, in order. Describe what happens in two or three plain sentences: who or
        what is visible, what they do, and where. Only describe what you can see. Do not mention frames or images.
        """;

    // Every image takes about 1,000 tokens. The rest is for thinking and the answer. Some images need a lot of thinking,
    // but more room also takes more memory, so that is only for a second attempt.
    private static readonly ChatOptions[] Attempts =
    [
        new(Temperature: 0, ContextTokens: 8192, MaxAnswerTokens: 2000),
        new(Temperature: 0, ContextTokens: 16384, MaxAnswerTokens: 8000),
    ];

    // Ollama first finishes what it is busy with, and Brollo can't stop before this is done.
    private static readonly TimeSpan UnloadTimeout = TimeSpan.FromSeconds(3);

    private readonly OllamaClient _ollama = new(client, model);
    private ModelDetails? _details;

    public string? Describe(IReadOnlyList<byte[]> frames, CancellationToken cancellationToken) =>
        DescribeAsync(frames, cancellationToken).GetAwaiter().GetResult();

    public void Unload()
    {
        // The user can install another version of the model before the next scan.
        _details = null;
        using var timeout = new CancellationTokenSource(UnloadTimeout);
        try
        {
            _ollama.ChatAsync(new ChatRequest(model, [], null, 0), timeout.Token).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception
            is DescriberUnavailableException or IOException or OperationCanceledException)
        {
            // Without Ollama or the model, there is nothing to free.
        }
    }

    private async Task<string?> DescribeAsync(IReadOnlyList<byte[]> frames, CancellationToken cancellationToken)
    {
        if (_details is null)
        {
            await server.EnsureRunningAsync(cancellationToken);
            _details = await _ollama.GetDetailsAsync(cancellationToken);
        }

        if (!_details.CanSee)
        {
            throw new DescriberUnavailableException($"Videos can't be described, because {model} can't look at images.");
        }

        // Thinking keeps the reasoning of the model out of the answer, but not every model can do it.
        bool? think = _details.CanThink ? true : null;
        foreach (var options in Attempts)
        {
            var request = new ChatRequest(
                model, [new ChatMessage("user", Prompt, frames)], options, KeepAliveSeconds: 300, think);
            var answer = await _ollama.ChatAsync(request, cancellationToken);
            if (!answer.IsCutOff)
            {
                var text = answer.Message?.Content.Trim();
                return string.IsNullOrEmpty(text) ? null : text;
            }
        }

        throw new IOException("The model did not finish a description of the video.");
    }
}
