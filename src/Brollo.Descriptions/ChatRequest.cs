using System.Text.Json.Serialization;

namespace Brollo.Descriptions;

internal sealed record ChatRequest(
    string Model,
    IReadOnlyList<ChatMessage> Messages,
    ChatOptions? Options,
    [property: JsonPropertyName("keep_alive")] int KeepAliveSeconds,
    bool? Think = null,
    bool Stream = false);
