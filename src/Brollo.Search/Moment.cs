namespace Brollo.Search;

// Has a score when the image matches and a text when the words were said.
public sealed record Moment(TimeSpan Timestamp, float? Score, string? Text = null);
