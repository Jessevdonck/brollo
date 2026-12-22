namespace Brollo.Descriptions;

internal sealed record ChatMessage(string Role, string Content, IReadOnlyList<byte[]>? Images = null);
