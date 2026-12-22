using System.ComponentModel;

namespace Brollo.Api.Assistants;

public sealed record FoundMoment(
    double Seconds,
    [property: Description("What was said, when the words of the search were found in the speech.")] string? Speech);
