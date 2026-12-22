using System.Net.WebSockets;

namespace Brollo.Api.Pages;

// Decides whether someone closed the page, or the browser only removed a tab from memory.
public sealed class PageState(TimeProvider clock)
{
    // Browsers only clear tabs that nobody looked at for a while.
    private static readonly TimeSpan MaxHidden = TimeSpan.FromHours(1);

    private long? _hiddenSince;

    public void SetHidden(bool hidden) => _hiddenSince = hidden ? _hiddenSince ?? clock.GetTimestamp() : null;

    // The page closes with the normal status, but it gets no chance to do that when the whole browser closes.
    // The browser then sends "endpoint unavailable", and it does the same for a tab that it clears.
    public bool IsClosedByUser(WebSocketCloseStatus? status) => status switch
    {
        WebSocketCloseStatus.NormalClosure => true,
        WebSocketCloseStatus.EndpointUnavailable =>
            _hiddenSince is not { } since || clock.GetElapsedTime(since) < MaxHidden,
        _ => false,
    };
}
