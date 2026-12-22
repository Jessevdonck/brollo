using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Brollo.Api.Tests;

public sealed class LibraryEndpointsTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Another_folder_can_be_opened()
    {
        using var client = _factory.CreateClient();
        var other = Directory.CreateDirectory(Path.Combine(_factory.MediaFolder, "other")).FullName;

        var response = await Open(client, $"\"{other}\"");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(other, _factory.Restart.Requested);
    }

    [Fact]
    public async Task The_open_folder_does_not_start_again()
    {
        using var client = _factory.CreateClient();

        var response = await Open(client, _factory.MediaFolder + Path.DirectorySeparatorChar);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(_factory.Restart.Requested);
        var library = await client.GetFromJsonAsync<JsonElement>("/api/library", Cancellation);
        Assert.Equal(_factory.MediaFolder, library.GetProperty("folder").GetString());
        Assert.Equal(_factory.MediaFolder, library.GetProperty("knownFolders")[0].GetString());
    }

    [Fact]
    public async Task A_folder_that_can_not_be_opened_is_refused()
    {
        using var client = _factory.CreateClient();
        var root = Path.GetDirectoryName(_factory.MediaFolder)!;

        Assert.Contains("full path", await FindProblem(client, null));
        Assert.Contains("full path", await FindProblem(client, "media"));
        Assert.Contains("does not exist", await FindProblem(client, Path.Combine(root, "missing")));
        Assert.Contains("keeps its own files", await FindProblem(client, root));
        Assert.Null(_factory.Restart.Requested);
    }

    [Fact]
    public async Task Without_a_folder_only_a_folder_can_be_chosen()
    {
        using var empty = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Library:MediaFolder", "");
            builder.UseSetting("Library:IndexPath", "");
        });
        using var client = empty.CreateClient();

        var library = await client.GetFromJsonAsync<JsonElement>("/api/library", Cancellation);
        Assert.Equal(JsonValueKind.Null, library.GetProperty("folder").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/search", Cancellation)).StatusCode);
        Assert.Equal("the page", await client.GetStringAsync("/", Cancellation));

        Assert.Equal(HttpStatusCode.Accepted, (await Open(client, _factory.MediaFolder)).StatusCode);
    }

    [Fact]
    public async Task Folders_can_be_listed()
    {
        using var client = _factory.CreateClient();
        Directory.CreateDirectory(Path.Combine(_factory.MediaFolder, "b"));
        Directory.CreateDirectory(Path.Combine(_factory.MediaFolder, "A"));
        Directory.CreateDirectory(Path.Combine(_factory.MediaFolder, ".config"));

        var listing = await client.GetFromJsonAsync<JsonElement>(
            $"/api/folders?path={Uri.EscapeDataString(_factory.MediaFolder)}", Cancellation);
        var start = await client.GetFromJsonAsync<JsonElement>("/api/folders", Cancellation);

        Assert.Equal(_factory.MediaFolder, listing.GetProperty("folder").GetString());
        Assert.Equal(Path.GetDirectoryName(_factory.MediaFolder), listing.GetProperty("parent").GetString());
        Assert.Equal(
            ["A", "b"],
            listing.GetProperty("subfolders").EnumerateArray().Select(folder => Path.GetFileName(folder.GetString())));
        Assert.Equal(JsonValueKind.Null, start.GetProperty("folder").ValueKind);
        Assert.NotEqual(0, start.GetProperty("subfolders").GetArrayLength());
        Assert.Equal(
            HttpStatusCode.BadRequest, (await client.GetAsync("/api/folders?path=media", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task A_folder_can_be_picked_in_a_window()
    {
        using var client = _factory.CreateClient();
        Assert.True(await CanPickFolder(client));
        Assert.Equal(Path.Combine("C:", "chosen"), await Pick(client, "?start=C:"));
        Assert.Null(await Pick(client, ""));

        _factory.FolderPicker.IsAvailable = false;

        Assert.False(await CanPickFolder(client));
        Assert.Equal(
            HttpStatusCode.NotFound, (await client.PostAsync("/api/folders/pick", null, Cancellation)).StatusCode);
    }

    [Theory]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("::1", HttpStatusCode.OK)]
    [InlineData("192.168.1.5", HttpStatusCode.Forbidden)]
    public async Task Other_computers_can_not_look_through_the_folders(string address, HttpStatusCode expected)
    {
        _ = _factory.CreateClient();

        var context = await _factory.Server.SendAsync(
            context =>
            {
                context.Request.Path = "/api/folders";
                context.Request.Headers.Host = "localhost";
                context.Connection.RemoteIpAddress = IPAddress.Parse(address);
            },
            Cancellation);

        Assert.Equal((int)expected, context.Response.StatusCode);
    }

    [Fact]
    public async Task Other_websites_can_not_look_through_the_folders()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/folders", Cancellation)).StatusCode);
    }

    private static Task<HttpResponseMessage> Open(HttpClient client, string? folder) =>
        client.PutAsJsonAsync("/api/library", new { folder }, Cancellation);

    private static async Task<string> FindProblem(HttpClient client, string? folder)
    {
        var response = await Open(client, folder);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Cancellation);
    }

    private static async Task<bool> CanPickFolder(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/library", Cancellation))
            .GetProperty("canPickFolder").GetBoolean();

    private static async Task<string?> Pick(HttpClient client, string query)
    {
        var response = await client.PostAsync($"/api/folders/pick{query}", null, Cancellation);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("folder").GetString();
    }
}
