using System.Text.Json.Serialization;

namespace Brollo.Descriptions;

internal sealed record ChatOptions(
    double Temperature,
    [property: JsonPropertyName("num_ctx")] int ContextTokens,
    [property: JsonPropertyName("num_predict")] int MaxAnswerTokens);
