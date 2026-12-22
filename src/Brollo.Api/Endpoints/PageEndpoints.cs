using System.Net.WebSockets;
using Brollo.Api.Pages;

namespace Brollo.Api.Endpoints;

internal static class PageEndpoints
{
    public static void MapPage(this IEndpointRouteBuilder api) => api.MapGet("/page", FollowPage);

    // Every open page keeps one connection, so the app knows when the last one is closed.
    private static async Task<IResult> FollowPage(
        HttpContext context, OpenPages pages, IHostApplicationLifetime lifetime)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return TypedResults.Problem(
                "This address only accepts WebSocket connections.", statusCode: StatusCodes.Status400BadRequest);
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var closedByUser = false;
        pages.Add();
        try
        {
            closedByUser = await WaitUntilClosed(socket, lifetime.ApplicationStopping);
        }
        finally
        {
            pages.Remove(closedByUser);
        }

        return TypedResults.Empty;
    }

    private static async Task<bool> WaitUntilClosed(WebSocket socket, CancellationToken stopping)
    {
        var page = new PageState(TimeProvider.System);
        var buffer = new byte[16];
        try
        {
            while (true)
            {
                var message = await socket.ReceiveAsync(buffer, stopping);
                if (message.MessageType == WebSocketMessageType.Close)
                {
                    return page.IsClosedByUser(socket.CloseStatus);
                }

                page.SetHidden(buffer.AsSpan(0, message.Count).SequenceEqual("hidden"u8));
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            return false;
        }
    }
}
