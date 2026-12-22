using System.ComponentModel;
using System.Globalization;
using Brollo.Api.Folders;
using Brollo.Api.Search;
using Brollo.Api.Thumbnails;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Brollo.Api.Assistants;

// What an AI assistant can do with the library. Nothing here changes a file or the index.
[McpServerToolType]
public sealed class MediaTools(
    SearchLibrary library,
    MediaIndex index,
    DetailsIndex details,
    PlaceIndex places,
    DescriptionIndex descriptions,
    SpeechIndex speech,
    PersonIndex people,
    MediaLocator locator,
    ThumbnailCache thumbnails,
    IOptions<LibraryOptions> options)
{
    // An assistant can only read so much at once, and a long video has thousands of sentences.
    private const int MaxTexts = 200;
    private const int MaxPlaces = 200;

    [McpServerTool(Name = "search_media", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Searches the user's own photos and videos by what they show and by what is said in them. "
        + "Give a query, filters, or both. Without a query, the newest files come first.")]
    public IReadOnlyList<FoundMedia> Search(
        [Description("What to look for in plain English, such as \"hiking in the forest\". Can contain names from list_people.")] string? query = null,
        [Description("Only files with all these people. The ids come from list_people.")] long[]? personIds = null,
        [Description("The first day, such as 2024-07-01.")] string? from = null,
        [Description("The last day, such as 2024-07-31.")] string? to = null,
        [Description("A city, region or country, such as \"Austria\". See list_places.")] string? place = null,
        [Description("The most files to return, 200 at most.")] int limit = 20)
    {
        var request = new SearchRequest(
            string.IsNullOrWhiteSpace(query) ? null : query,
            personIds ?? [],
            ToDay(from),
            ToDay(to),
            string.IsNullOrWhiteSpace(place) ? null : place,
            limit);
        if (SearchRequestValidator.FindProblem(request) is var (_, message))
        {
            throw new McpException(message);
        }

        return [.. library.Search(request, options.Value.MinScore).Select(result => new FoundMedia(
            result.FileId,
            result.Path,
            result.Kind.ToString(),
            ToText(details.Find(result.FileId)?.TakenAt),
            [.. result.Moments.Select(moment => new FoundMoment(moment.Timestamp.TotalSeconds, moment.Text))]))];
    }

    [McpServerTool(Name = "list_people", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the people the user gave a name, with the number of photos and videos they are in.")]
    public IReadOnlyList<NamedPerson> ListPeople() =>
        [.. people.GetPeople()
            .Where(person => person.Name is not null)
            .Select(person => new NamedPerson(person.Id, person.Name!, person.FileCount))];

    [McpServerTool(Name = "list_places", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the countries, regions and cities where the user's photos and videos were made, "
        + "the ones with the most files first.")]
    public IReadOnlyList<PlaceCount> ListPlaces(
        [Description("The most places to return, 200 at most.")] int limit = 50) =>
        limit is >= 1 and <= MaxPlaces
            ? [.. places.GetPlaces().Take(limit)]
            : throw new McpException($"Choose a limit between 1 and {MaxPlaces}.");

    [McpServerTool(Name = "get_media", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Tells when and where a photo or video was made, what happens in a video and what is said in it.")]
    public MediaInfo Get(
        [Description("The id from search_media.")] long id,
        [Description("Leaves out the texts before this moment in a video.")] double fromSeconds = 0)
    {
        var file = index.FindFile(id) ?? throw NotFound(id);
        var found = details.Find(id);
        var place = places.Find(id);
        var described = GetTexts(descriptions, id, fromSeconds);
        var spoken = GetTexts(speech, id, fromSeconds);

        // Both stop at the same moment, so the next call continues without gaps.
        var end = new[] { described, spoken }.Min(texts => texts.ElementAtOrDefault(MaxTexts)?.Seconds);
        return new MediaInfo(
            id,
            file.Path,
            file.Kind.ToString(),
            ToText(found?.TakenAt),
            found?.Position?.Latitude,
            found?.Position?.Longitude,
            place?.Place.Labels[0],
            place?.IsEstimated == true,
            [.. described.Where(text => end is null || text.Seconds < end)],
            [.. spoken.Where(text => end is null || text.Seconds < end)],
            end);
    }

    [McpServerTool(Name = "view_media", ReadOnly = true, OpenWorld = false)]
    [Description("Shows a small version of a photo, or one moment of a video.")]
    public async Task<ImageContentBlock> View(
        [Description("The id from search_media.")] long id,
        [Description("The moment in a video, in seconds from the start.")] double seconds = 0,
        CancellationToken cancellationToken = default)
    {
        if (seconds is not (>= 0 and < 1_000_000))
        {
            throw new McpException("The moment must be a number of seconds from the start.");
        }

        var (file, path) = locator.Find(id) ?? throw NotFound(id);
        var view = new ThumbnailView(TimeSpan.FromSeconds(seconds), ThumbnailSize.Small);
        try
        {
            await using var image = await thumbnails.GetAsync(id, file, path, view, cancellationToken)
                ?? throw new McpException("The video has no image at this moment.");
            using var copy = new MemoryStream();
            await image.CopyToAsync(copy, cancellationToken);
            return ImageContentBlock.FromBytes(copy.ToArray(), "image/jpeg");
        }
        catch (UnreadableMediaException)
        {
            throw new McpException("This file can't be read.");
        }
    }

    // As a real date, it would need a time zone, and photos don't have one.
    private static string? ToText(DateTime? takenAt) => takenAt?.ToString("s", CultureInfo.InvariantCulture);

    private static DateOnly? ToDay(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : throw new McpException($"'{text}' is not a day. Write it like 2024-07-31.");
    }

    private static MediaText[] GetTexts(TextIndex texts, long id, double fromSeconds) =>
        [.. texts.Get(id)
            .Select(text => new MediaText(text.Start.TotalSeconds, text.Text))
            .Where(text => text.Seconds >= fromSeconds)];

    private static McpException NotFound(long id) => new($"There is no photo or video with id {id}.");
}
