using Brollo.Api.Folders;
using Brollo.Api.Thumbnails;
using Brollo.Indexing.Media;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace Brollo.Api.Endpoints;

internal static class FileEndpoints
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new()
    {
        Mappings = { [".heic"] = "image/heic", [".mkv"] = "video/x-matroska" },
    };

    public static void MapFiles(this IEndpointRouteBuilder api)
    {
        api.MapGet("/files/{id:long}/content", GetContent);
        api.MapGet("/files/{id:long}/thumbnail", GetThumbnail);
        api.MapGet("/files/{id:long}/place", GetPlace);
        api.MapGet("/files/{id:long}/descriptions", (long id, DescriptionIndex descriptions) => descriptions.Get(id));
        api.MapPost("/files/{id:long}/show", ShowInFolder).AddEndpointFilter<LocalOnlyFilter>();
    }

    private static Results<PhysicalFileHttpResult, NotFound> GetContent(
        long id, MediaLocator locator, HttpResponse response)
    {
        if (locator.Find(id) is not var (file, path))
        {
            return TypedResults.NotFound();
        }

        // The date alone is not enough: in another folder, the same id can belong to an older file.
        response.Headers.CacheControl = "private, no-cache";
        var current = new FileInfo(path);
        var version = new EntityTagHeaderValue($"\"{current.LastWriteTimeUtc.Ticks:x}-{current.Length:x}\"");
        return TypedResults.PhysicalFile(path, GetContentType(file), enableRangeProcessing: true, entityTag: version);
    }

    // A video can have the name of a photo. A browser does not play it with the type of a photo.
    private static string GetContentType(MediaFile file)
    {
        var (prefix, usual) = file.Kind == MediaKind.Video ? ("video/", "video/mp4") : ("image/", "image/jpeg");
        return ContentTypes.TryGetContentType(file.Path, out var known) && known.StartsWith(prefix, StringComparison.Ordinal)
            ? known
            : usual;
    }

    private static Results<NoContent, NotFound> ShowInFolder(long id, MediaLocator locator, IFolderOpener folders)
    {
        if (locator.Find(id) is not var (_, path))
        {
            return TypedResults.NotFound();
        }

        folders.ShowFile(path);
        return TypedResults.NoContent();
    }

    private static PlaceInfo? GetPlace(long id, PlaceIndex places) =>
        places.Find(id) is var (place, isEstimated) ? new PlaceInfo(place.Labels[0], isEstimated) : null;

    private static async Task<Results<FileStreamHttpResult, NotFound, ValidationProblem>> GetThumbnail(
        long id,
        ThumbnailSender thumbnails,
        HttpResponse response,
        CancellationToken cancellationToken,
        double at = 0,
        ThumbnailSize size = ThumbnailSize.Small)
    {
        if (!double.IsFinite(at) || at < 0 || at > TimeSpan.FromDays(7).TotalSeconds)
        {
            return Validation.Problem(nameof(at), "Enter a time in seconds.");
        }

        if (!Enum.IsDefined(size))
        {
            return Validation.Problem(nameof(size), "Choose Small or Large.");
        }

        var view = new ThumbnailView(TimeSpan.FromSeconds(at), size);
        var result = await thumbnails.SendAsync(id, view, response, cancellationToken);
        return result.Result is FileStreamHttpResult image ? image : TypedResults.NotFound();
    }
}
