using System.Globalization;
using System.Text.RegularExpressions;
using Brollo.Indexing.Places;

namespace Brollo.Indexing.Details;

internal static partial class VideoDetailsParser
{
    // Cameras without a clock count from 1904 or 1970.
    private const int FirstYear = 1990;

    public static (DateTime? TakenAt, GeoPosition? Position) Parse(IReadOnlyDictionary<string, string> tags) =>
        (ParseTime(tags), ParsePosition(tags));

    private static DateTime? ParseTime(IReadOnlyDictionary<string, string> tags)
    {
        // iPhones write the time at the place itself. Other cameras only write UTC, so use the time zone of this computer.
        if (ParseMoment(tags.GetValueOrDefault("com.apple.quicktime.creationdate")) is { } local)
        {
            return local.DateTime;
        }

        return ParseMoment(tags.GetValueOrDefault("creation_time"))?.LocalDateTime;
    }

    private static DateTimeOffset? ParseMoment(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
        && time.Year >= FirstYear
            ? time
            : null;

    private static GeoPosition? ParsePosition(IReadOnlyDictionary<string, string> tags)
    {
        var text = tags.GetValueOrDefault("com.apple.quicktime.location.ISO6709") ?? tags.GetValueOrDefault("location");
        var match = Position().Match(text ?? "");
        return match.Success ? GeoPosition.Create(ToNumber(match.Groups[1]), ToNumber(match.Groups[2])) : null;
    }

    private static double ToNumber(Group group) => double.Parse(group.Value, CultureInfo.InvariantCulture);

    // Such as "+51.0543+003.7174+010.000/".
    [GeneratedRegex(@"^([+-]\d{1,2}(?:\.\d+)?)([+-]\d{1,3}(?:\.\d+)?)")]
    private static partial Regex Position();
}
