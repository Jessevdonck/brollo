using System.ComponentModel;

namespace Brollo.Api.Assistants;

public sealed record FoundMedia(
    [property: Description("Use this id with get_media and view_media.")] long Id,
    [property: Description("Relative to the media folder.")] string Path,
    string Kind,
    [property: Description("In the local time of the camera.")] string? TakenAt,
    [property: Description("The best moments of a video, best first.")] IReadOnlyList<FoundMoment> Moments);
