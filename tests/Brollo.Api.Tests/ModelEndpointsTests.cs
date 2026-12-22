using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brollo.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Brollo.Api.Tests;

public sealed class ModelEndpointsTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Without_models_they_are_downloaded_first()
    {
        using var app = CreateAppWithoutModels();
        using var client = app.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/index", Cancellation)).StatusCode);
        var before = await GetModels(client);
        Assert.False(before.GetProperty("canSearch").GetBoolean());
        Assert.Equal([false, false, false], GetInstalled(before));

        var response = await client.PostAsJsonAsync("/api/models", new { parts = new[] { "places" } }, Cancellation);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var after = await GetModels(client);
        while (after.GetProperty("download").GetProperty("running").GetBoolean())
        {
            await Task.Delay(20, Cancellation);
            after = await GetModels(client);
        }

        Assert.Equal(JsonValueKind.Null, after.GetProperty("download").GetProperty("error").ValueKind);
        Assert.True(after.GetProperty("canSearch").GetBoolean());
        Assert.Equal([true, true, false], GetInstalled(after));

        // The restart is asked for just after the download is ready.
        var restart = await _factory.Restart.Request.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        Assert.Equal(_factory.MediaFolder, restart);
        Assert.Equal("search", await File.ReadAllTextAsync(Path.Combine(_root, "image", "search.bin"), Cancellation));
    }

    [Fact]
    public async Task A_hidden_part_is_not_downloaded_and_only_shown_when_its_files_are_there()
    {
        using var app = CreateAppWithoutModels(hidden: "faces");
        using var client = app.CreateClient();
        Assert.Equal(["search", "places"], GetIds(await GetModels(client)));

        await client.PostAsJsonAsync("/api/models", new { parts = new[] { "faces" } }, Cancellation);
        await _factory.Restart.Request.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        Assert.False(Directory.Exists(Path.Combine(_root, "faces")));

        Directory.CreateDirectory(Path.Combine(_root, "faces"));
        await File.WriteAllTextAsync(Path.Combine(_root, "faces", "faces.bin"), "faces", Cancellation);

        Assert.Equal(["search", "places", "faces"], GetIds(await GetModels(client)));
    }

    [Fact]
    public async Task A_part_that_does_not_fit_on_the_disk_is_refused()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows knows the free space of a folder that is not there.");
        using var app = CreateAppWithoutModels(size: long.MaxValue / 8);
        using var client = app.CreateClient();

        var response = await client.PostAsJsonAsync("/api/models", new { parts = Array.Empty<string>() }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("free space", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public void The_real_list_of_models_is_complete()
    {
        var path = Path.Combine(FindProject(), "models.json");
        var catalog = ModelCatalog.Load(path, new LibraryOptions
        {
            ModelFolder = Path.Combine(_root, "image"),
            ModelDownloadUrl = "https://example.com/models/",
        });

        Assert.Equal("search", Assert.Single(catalog.Parts, part => part.IsRequired).Id);
        Assert.All(catalog.Parts, part => Assert.False(catalog.IsInstalled(part)));
        Assert.All(catalog.Parts.SelectMany(part => part.Files), file =>
        {
            Assert.Equal(64, file.Sha256.Length);
            Assert.True(file.Size > 0);
            Assert.Equal("https", catalog.GetUrl(file).Scheme);
        });
    }

    private static async Task<JsonElement> GetModels(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/api/models", Cancellation);

    private static bool[] GetInstalled(JsonElement models) =>
        [.. models.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("isInstalled").GetBoolean())];

    private static string[] GetIds(JsonElement models) =>
        [.. models.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("id").GetString()!)];

    private static string FindProject()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Brollo.slnx")))
        {
            folder = folder.Parent!;
        }

        return Path.Combine(folder.FullName, "src", "Brollo.Api");
    }

    private WebApplicationFactory<Program> CreateAppWithoutModels(long? size = null, string? hidden = null)
    {
        var parts = new[] { "search", "places", "faces" }.Select(id => new ModelPart(
            id, id, id, id == "search", true,
            [new ModelFile($"{id}.bin", size ?? id.Length, Hash(id), id)], id == hidden));
        var catalog = Path.Combine(_root, "models.json");
        File.WriteAllText(catalog, JsonSerializer.Serialize(parts, JsonSerializerOptions.Web));
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Library:ModelCatalog", catalog);
            builder.UseSetting("Library:ModelDownloadUrl", "https://example.com/");
            builder.UseSetting("Library:ModelFolder", Path.Combine(_root, "image"));
            builder.UseSetting("Library:PlacesFolder", Path.Combine(_root, "places"));
            builder.UseSetting("Library:FaceModelFolder", Path.Combine(_root, "faces"));
            builder.ConfigureServices(services => services.AddHttpClient<ModelDownloader>()
                .ConfigurePrimaryHttpMessageHandler(() => new NameServer()));
        });
    }

    private static string Hash(string content) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    // Answers with the last part of the address.
    private sealed class NameServer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage
            {
                Content = new StringContent(request.RequestUri!.AbsolutePath.TrimStart('/')),
            });
    }
}
