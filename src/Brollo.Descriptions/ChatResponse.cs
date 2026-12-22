using System.Text.Json.Serialization;

namespace Brollo.Descriptions;

internal sealed record ChatResponse(ChatMessage? Message, [property: JsonPropertyName("done_reason")] string? DoneReason)
{
    // The model ran out of tokens, so the text is empty or stops halfway.
    public bool IsCutOff => DoneReason == "length";
}
