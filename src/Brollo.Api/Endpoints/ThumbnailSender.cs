using Brollo.Api.Folders;
using Brollo.Api.Thumbnails;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace Brollo.Api.Endpoints;

public sealed class ThumbnailSender(MediaLocator locator, ThumbnailCache cache)
{
    public async Task<Results<FileStreamHttpResult, NotFound>> SendAsync(
        long fileId, ThumbnailView view, HttpResponse response, CancellationToken cancellationToken)
    {
        if (locator.Find(fileId) is not var (file, path))
        {
            return TypedResults.NotFound();
        }

        try
        {
            var thumbnail = await cache.GetAsync(fileId, file, path, view, cancellationToken);
            if (thumbnail is null)
            {
                return TypedResults.NotFound();
            }

            // The browser asks every time if its copy is still right. A file can change, and a new index can give
            // the same id to another file.
            response.Headers.CacheControl = "private, no-cache";
            var version = new EntityTagHeaderValue($"\"{file.ModifiedTicks:x}-{view.FileName}\"");
            return TypedResults.Stream(thumbnail, "image/jpeg", entityTag: version);
        }
        catch (UnreadableMediaException)
        {
            return TypedResults.NotFound();
        }
    }
}
