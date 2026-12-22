using System.Net.WebSockets;
using Brollo.Api.Pages;

namespace Brollo.Api.Tests;

public sealed class PageStateTests
{
    private readonly ManualClock _clock = new();
    private readonly PageState _page;

    public PageStateTests() => _page = new PageState(_clock);

    [Fact]
    public void Closing_the_page_or_the_browser_counts_as_closed()
    {
        _clock.Minutes = 120;

        Assert.True(_page.IsClosedByUser(WebSocketCloseStatus.NormalClosure));
        Assert.True(_page.IsClosedByUser(WebSocketCloseStatus.EndpointUnavailable));
        Assert.False(_page.IsClosedByUser(null));
    }

    [Fact]
    public void A_tab_that_was_hidden_for_long_can_be_cleared_by_the_browser()
    {
        _page.SetHidden(true);
        _clock.Minutes = 59;
        _page.SetHidden(true);
        Assert.True(_page.IsClosedByUser(WebSocketCloseStatus.EndpointUnavailable));

        _clock.Minutes = 61;
        Assert.False(_page.IsClosedByUser(WebSocketCloseStatus.EndpointUnavailable));
        Assert.True(_page.IsClosedByUser(WebSocketCloseStatus.NormalClosure));

        _page.SetHidden(false);
        Assert.True(_page.IsClosedByUser(WebSocketCloseStatus.EndpointUnavailable));
    }

    private sealed class ManualClock : TimeProvider
    {
        public int Minutes { get; set; }

        public override long TimestampFrequency => 1;

        public override long GetTimestamp() => Minutes * 60;
    }
}
