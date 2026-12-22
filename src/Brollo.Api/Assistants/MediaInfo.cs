using System.ComponentModel;

namespace Brollo.Api.Assistants;

public sealed record MediaInfo(
    long Id,
    string Path,
    string Kind,
    DateTime? TakenAt,
    double? Latitude,
    double? Longitude,
    string? Place,
    [property: Description("The place comes from another photo of the same day, so it can be wrong.")]
    bool IsPlaceEstimated,
    IReadOnlyList<MediaText> Descriptions,
    IReadOnlyList<MediaText> Speech,
    [property: Description("Only for a long video: call get_media again with this as fromSeconds to read on.")]
    double? ContinuesAt);
