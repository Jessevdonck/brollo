using System.Net;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Brollo.Api.Tests;

public sealed class PageEndpointsTests : IDisposable
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

    private readonly ApiFactory _factory = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Closing_the_last_page_stops_the_app()
    {
        using var app = Start(Delay);
        using var first = await OpenPage(app);
        using var second = await OpenPage(app);

        await Close(first);
        Assert.False(await Stops(app, Delay * 3));

        await Close(second);
        Assert.True(await Stops(app, MaxWait));
    }

    [Fact]
    public async Task Reloading_the_page_does_not_stop_the_app()
    {
        using var app = Start(Delay);
        using var page = await OpenPage(app);

        await Close(page);
        using var reloaded = await OpenPage(app);

        Assert.False(await Stops(app, Delay * 3));
    }

    [Fact]
    public async Task A_lost_connection_does_not_stop_the_app()
    {
        using var app = Start(TimeSpan.Zero);
        using var page = await OpenPage(app);

        page.Abort();

        Assert.False(await Stops(app, Delay));
    }

    [Fact]
    public async Task The_app_keeps_running_without_the_setting()
    {
        using var app = Start(null);
        using var page = await OpenPage(app);

        await Close(page);

        Assert.False(await Stops(app, Delay));
    }

    [Fact]
    public async Task An_open_page_does_not_hold_up_a_stop()
    {
        using var app = Start(null);
        using var page = await OpenPage(app);

        app.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        await Assert.ThrowsAnyAsync<Exception>(
            () => page.ReceiveAsync(new byte[1], Cancellation).WaitAsync(MaxWait, Cancellation));
    }

    [Fact]
    public async Task Other_websites_and_normal_requests_are_refused()
    {
        using var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/page", Cancellation)).StatusCode);

        client.DefaultRequestHeaders.Add("Origin", "https://example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/page", Cancellation)).StatusCode);
    }

    private WebApplicationFactory<Program> Start(TimeSpan? delay) => _factory.WithWebHostBuilder(
        builder => builder.UseSetting("Library:StopAfterPageCloses", delay?.ToString()));

    private static Task<WebSocket> OpenPage(WebApplicationFactory<Program> app) =>
        app.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/api/page"), Cancellation);

    private static Task Close(WebSocket page) =>
        page.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, Cancellation);

    private static async Task<bool> Stops(WebApplicationFactory<Program> app, TimeSpan wait)
    {
        var stopping = app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        return await Task.Run(() => stopping.WaitHandle.WaitOne(wait), Cancellation);
    }
}
