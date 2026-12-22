namespace Brollo.Api.Endpoints;

// Browsers send these headers themselves, so another website can't load photos from the library.
public sealed class CrossSiteGuard(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context) =>
        IsFromOtherWebsite(context.Request)
            ? TypedResults.Problem(
                "Requests from other websites are not allowed.",
                statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context)
            : next(context);

    private static bool IsFromOtherWebsite(HttpRequest request) =>
        request.Headers["Sec-Fetch-Site"] == "cross-site"
        || (request.Headers.Origin.Count > 0 && !IsKnownOrigin(request.Headers.Origin.ToString(), request.Host.Host));

    // During development, the page has its own port on this computer.
    private static bool IsKnownOrigin(string origin, string host) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var url)
        && (url.Scheme is "http" or "https")
        && (url.IsLoopback || url.Host.Equals(host, StringComparison.OrdinalIgnoreCase));
}
