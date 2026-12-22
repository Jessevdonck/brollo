using System.Net;

namespace Brollo.Api.Endpoints;

// Someone who opens Brollo to the network still doesn't let other computers look through all folders.
public sealed class LocalOnlyFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        IsLocal(context.HttpContext.Connection.RemoteIpAddress)
            ? await next(context)
            : TypedResults.Problem(
                "Folders can only be opened on the computer that runs Brollo.",
                statusCode: StatusCodes.Status403Forbidden);

    // Connections without an address do not come from the network.
    private static bool IsLocal(IPAddress? address) => address is null || IPAddress.IsLoopback(address);
}
