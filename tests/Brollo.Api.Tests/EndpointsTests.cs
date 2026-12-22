using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brollo.Api.Search;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using Brollo.Places;
using ImageMagick;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Brollo.Api.Tests;

public sealed class EndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_returns_the_matching_file_and_its_content()
    {
        await WaitForScan();

        var results = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=red", Cancellation);

        var result = Assert.Single(results.EnumerateArray());
        Assert.Equal("red.png", result.GetProperty("path").GetString());
        Assert.Equal("Photo", result.GetProperty("kind").GetString());

        var content = await _client.GetAsync($"/api/files/{result.GetProperty("fileId")}/content", Cancellation);
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal("image/png", content.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_video_with_the_name_of_a_photo_is_served_as_a_video()
    {
        await WaitForScan();
        await File.WriteAllTextAsync(Path.Combine(factory.MediaFolder, "clip.jpg"), "a video", Cancellation);
        var index = factory.Services.GetRequiredService<MediaIndex>();
        index.Save([(new MediaFile("clip.jpg", MediaKind.Video, 1, 1), [new FrameEmbedding(null, [0f, 1f])])]);
        var id = index.GetFrames().Single(frame => frame.Path == "clip.jpg").FileId;

        var content = await _client.GetAsync($"/api/files/{id}/content", Cancellation);

        index.Remove(["clip.jpg"]);
        File.Delete(Path.Combine(factory.MediaFolder, "clip.jpg"));
        Assert.Equal("video/mp4", content.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData("/people/3", HttpStatusCode.OK)]
    [InlineData("/api/unknown", HttpStatusCode.NotFound)]
    [InlineData("/missing.js", HttpStatusCode.NotFound)]
    public async Task Addresses_of_the_page_can_be_reloaded(string url, HttpStatusCode expected)
    {
        var response = await _client.GetAsync(url, Cancellation);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(
            expected == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Cancellation) == "the page");
        Assert.Equal(expected == HttpStatusCode.OK, response.Headers.CacheControl?.NoCache == true);
    }

    [Fact]
    public async Task Search_also_finds_spoken_words()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        factory.Services.GetRequiredService<SpeechIndex>().Save(
            id, [new TimedText(TimeSpan.FromSeconds(75), TimeSpan.FromSeconds(80), "Welcome to the harbor")]);

        var results = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=harbor", Cancellation);

        var moment = results.EnumerateArray().Single(result => result.GetProperty("path").GetString() == "red.png")
            .GetProperty("moments")[0];
        Assert.Equal(75, moment.GetProperty("timestamp").GetDouble());
        Assert.Equal("Welcome to the harbor", moment.GetProperty("text").GetString());
    }

    [Fact]
    public async Task The_folder_only_opens_for_a_file_of_the_library()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;

        async Task<HttpStatusCode> Show(long file, string? origin = null, string address = "127.0.0.1")
        {
            var context = await factory.Server.SendAsync(
                context =>
                {
                    context.Request.Method = HttpMethods.Post;
                    context.Request.Path = $"/api/files/{file}/show";
                    context.Request.Headers.Host = "localhost";
                    context.Request.Headers.Origin = origin;
                    context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                },
                Cancellation);
            return (HttpStatusCode)context.Response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.NotFound, await Show(12345));
        Assert.Equal(HttpStatusCode.Forbidden, await Show(id, origin: "https://example.com"));
        Assert.Equal(HttpStatusCode.Forbidden, await Show(id, address: "192.168.1.5"));
        Assert.Null(factory.FolderOpener.Shown);

        Assert.Equal(HttpStatusCode.NoContent, await Show(id, origin: "http://localhost"));
        Assert.Equal(Path.Combine(factory.MediaFolder, "red.png"), factory.FolderOpener.Shown);
    }

    [Fact]
    public async Task Browsers_can_keep_a_thumbnail_until_the_file_changes()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "wide.png").FileId;
        var first = await _client.GetAsync($"/api/files/{id}/thumbnail", Cancellation);

        async Task<HttpStatusCode> Ask(string version)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/files/{id}/thumbnail");
            request.Headers.TryAddWithoutValidation("If-None-Match", version);
            return (await _client.SendAsync(request, Cancellation)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.NotModified, await Ask(first.Headers.ETag!.Tag));
        Assert.Equal(HttpStatusCode.OK, await Ask("\"other\""));
    }

    [Theory]
    [InlineData("/api/search")]
    [InlineData("/api/search?query=red")]
    public async Task A_changed_file_gets_another_version(string url)
    {
        await WaitForScan();
        var index = factory.Services.GetRequiredService<MediaIndex>();
        var file = index.GetFiles().Single(file => file.Path == "red.png");
        var frames = index.GetFrames().Where(frame => frame.Path == "red.png")
            .Select(frame => new FrameEmbedding(frame.Timestamp, frame.Embedding)).ToArray();

        async Task<string?> GetVersion()
        {
            var results = await _client.GetFromJsonAsync<JsonElement>(url, Cancellation);
            return results.EnumerateArray().Single(result => result.GetProperty("path").GetString() == "red.png")
                .GetProperty("version").GetString();
        }

        var before = await GetVersion();
        index.Save([(file with { ModifiedTicks = file.ModifiedTicks + 1 }, frames)]);
        var after = await GetVersion();
        index.Save([(file, frames)]);

        Assert.NotNull(before);
        Assert.NotEqual(before, after);
        Assert.Equal(before, await GetVersion());
    }

    [Fact]
    public async Task Browsers_do_not_show_a_file_from_another_folder_with_the_same_id()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        var first = await _client.GetAsync($"/api/files/{id}/content", Cancellation);

        // A browser sends both, and the file from the other folder can be newer than this one.
        async Task<HttpStatusCode> Ask(string version, DateTimeOffset modified)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/files/{id}/content");
            request.Headers.TryAddWithoutValidation("If-None-Match", version);
            request.Headers.IfModifiedSince = modified;
            return (await _client.SendAsync(request, Cancellation)).StatusCode;
        }

        Assert.True(first.Headers.CacheControl?.NoCache);
        Assert.Equal(HttpStatusCode.NotModified, await Ask(first.Headers.ETag!.Tag, DateTimeOffset.UtcNow));
        Assert.Equal(HttpStatusCode.OK, await Ask("\"other\"", DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task People_can_get_a_name_and_their_faces_can_be_moved()
    {
        await WaitForScan();
        var index = factory.Services.GetRequiredService<MediaIndex>();
        var id = index.GetFrames().Single(frame => frame.Path == "wide.png").FileId;
        factory.Services.GetRequiredService<FaceIndex>().Save(
            id, [new FoundFace(null, new FaceArea(0.8, 0, 0.1, 0.4), 1, [1f, 0f])]);
        var people = factory.Services.GetRequiredService<PersonIndex>();
        const long face = 1;

        var moved = await _client.PostAsJsonAsync("/api/faces/move", new { faceIds = new[] { face } }, Cancellation);
        var person = (await moved.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetInt64();
        var named = await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = " Anna " }, Cancellation);
        var unnamed = await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = " " }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, named.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unnamed.StatusCode);
        Assert.Equal([new Person(person, "Anna", 1, face)], people.GetPeople());
        var found = await _client.GetFromJsonAsync<JsonElement>($"/api/search?person={person}", Cancellation);
        Assert.Equal(id, Assert.Single(found.EnumerateArray()).GetProperty("fileId").GetInt64());
        var typed = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=anna", Cancellation);
        Assert.Equal(id, Assert.Single(typed.EnumerateArray()).GetProperty("fileId").GetInt64());
        using var thumbnail = await GetImage($"/api/faces/{face}/thumbnail");
        Assert.Equal((240u, 240u), (thumbnail.Width, thumbnail.Height));
        Assert.Equal(
            HttpStatusCode.NotFound, (await _client.GetAsync("/api/faces/12345/thumbnail", Cancellation)).StatusCode);

        var inDutch = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=anna%20zwemt", Cancellation);
        Assert.Equal(id, Assert.Single(inDutch.EnumerateArray()).GetProperty("fileId").GetInt64());
        var literal = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=anna&literal=true", Cancellation);
        Assert.NotEqual(typed.GetRawText(), literal.GetRawText());
        var recognized = await _client.GetFromJsonAsync<NamedPerson[]>("/api/search/people?query=anna", Cancellation);
        Assert.Equal([new NamedPerson(person, "Anna")], recognized!);
        Assert.Equal("[]", await _client.GetStringAsync("/api/search/people?query=red", Cancellation));

        // Two people only become one when that is the intention.
        factory.Services.GetRequiredService<FaceIndex>().Save(
            index.GetFrames().Single(frame => frame.Path == "blue.png").FileId,
            [new FoundFace(null, new FaceArea(0, 0, 0.1, 0.1), 1, [0f, 1f])]);
        var other = people.MoveFaces([face + 1], "Anna Peeters");
        await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = "Anna Smit" }, Cancellation);
        var both = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=Anna", Cancellation);
        Assert.Equal(2, both.GetArrayLength());
        var photos = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=Anna&kind=Photo", Cancellation);
        Assert.Equal(both.GetRawText(), photos.GetRawText());
        Assert.Equal("[]", await _client.GetStringAsync("/api/search?query=Anna&kind=Video", Cancellation));
        await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = "Anna" }, Cancellation);
        var refused = await _client.PutAsJsonAsync($"/api/people/{other}/name", new { name = "anna" }, Cancellation);
        var joined = await _client.PutAsJsonAsync(
            $"/api/people/{other}/name", new { name = "anna", joinExisting = true }, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);

        // A search uses the new name at once, and no longer the old one.
        await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = "Sofie" }, Cancellation);
        Assert.Equal("[]", await _client.GetStringAsync("/api/search/people?query=anna", Cancellation));
        var renamed = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=sofie", Cancellation);
        Assert.Equal(2, renamed.GetArrayLength());
        var removed = await _client.DeleteAsync($"/api/people/{person}/name", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal("[]", await _client.GetStringAsync("/api/search/people?query=sofie", Cancellation));
        var missing = await _client.DeleteAsync("/api/people/12345/name", Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await _client.PutAsJsonAsync($"/api/people/{person}/name", new { name = "Anna" }, Cancellation);

        // Videos where someone only says the name come last.
        factory.Services.GetRequiredService<SpeechIndex>().Save(
            index.GetFrames().Single(frame => frame.Path == "red.png").FileId,
            [new TimedText(TimeSpan.Zero, TimeSpan.FromSeconds(1), "Anna is late.")]);
        var all = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=Anna", Cancellation);
        Assert.Equal(3, all.GetArrayLength());
        Assert.Equal("red.png", all[2].GetProperty("path").GetString());
    }

    [Fact]
    public async Task Search_also_finds_descriptions()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        factory.Services.GetRequiredService<DescriptionIndex>().Save(
            id, [new TimedText(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(200), "A dog runs on the beach.")]);

        var results = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=running dogs", Cancellation);
        var texts = await _client.GetFromJsonAsync<JsonElement>($"/api/files/{id}/descriptions", Cancellation);

        Assert.Contains(results.EnumerateArray(), result => result.GetProperty("fileId").GetInt64() == id
            && result.GetProperty("moments")[0].GetProperty("timestamp").GetDouble() == 120);
        Assert.Equal("A dog runs on the beach.", Assert.Single(texts.EnumerateArray()).GetProperty("text").GetString());
    }

    [Fact]
    public async Task Search_in_Dutch_finds_images_and_descriptions()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "blue.png").FileId;
        factory.Services.GetRequiredService<DescriptionIndex>().Save(
            id, [new TimedText(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(200), "A dog runs on the beach.")]);

        var images = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=rood", Cancellation);
        var described = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=rennende honden", Cancellation);

        Assert.Contains(images.EnumerateArray(), result => result.GetProperty("path").GetString() == "red.png");
        Assert.Contains(described.EnumerateArray(), result => result.GetProperty("fileId").GetInt64() == id
            && result.GetProperty("moments").GetArrayLength() == 1);
    }

    [Fact]
    public async Task Search_can_be_limited_to_a_period()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        factory.Services.GetRequiredService<DetailsIndex>().Save(id, new MediaDetails(new(2024, 7, 31, 20, 0, 0), null));

        var july = await _client.GetFromJsonAsync<JsonElement>("/api/search?from=2024-07-01&to=2024-07-31", Cancellation);
        var august = await _client.GetFromJsonAsync<JsonElement>(
            "/api/search?query=red&from=2024-08-01&to=2024-08-31", Cancellation);
        var wrong = await _client.GetAsync("/api/search?from=2024-08-01&to=2024-07-01", Cancellation);

        Assert.Equal("red.png", Assert.Single(july.EnumerateArray()).GetProperty("path").GetString());
        Assert.Empty(august.EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task Without_a_query_or_filter_the_newest_files_come_first()
    {
        await WaitForScan();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        factory.Services.GetRequiredService<DetailsIndex>().Save(id, new MediaDetails(new(2999, 1, 1), null));

        var all = await _client.GetFromJsonAsync<JsonElement>("/api/search", Cancellation);
        var photos = await _client.GetFromJsonAsync<JsonElement>("/api/search?kind=Photo", Cancellation);
        var videos = await _client.GetFromJsonAsync<JsonElement>("/api/search?kind=Video", Cancellation);

        Assert.True(all.GetArrayLength() > 1);
        Assert.Equal("red.png", all[0].GetProperty("path").GetString());
        Assert.Equal("red.png", photos[0].GetProperty("path").GetString());
        Assert.All(videos.EnumerateArray(), file => Assert.Equal("Video", file.GetProperty("kind").GetString()));
    }

    [Theory]
    [InlineData("/api/search?")]
    [InlineData("/api/search?query=red&")]
    public async Task Parts_of_a_list_fit_together(string url)
    {
        await WaitForScan();
        async Task<string[]> Get(int limit, int offset)
        {
            var results = await _client.GetFromJsonAsync<JsonElement>(
                $"{url}limit={limit}&offset={offset}", Cancellation);
            return [.. results.EnumerateArray().Select(result => result.GetProperty("path").GetString()!)];
        }

        var all = await Get(200, 0);
        var parts = new List<string>();
        for (var i = 0; i < all.Length; i++)
        {
            parts.AddRange(await Get(1, i));
        }

        Assert.NotEmpty(all);
        Assert.Equal(all, parts);
        Assert.Empty(await Get(200, all.Length));
    }

    [Fact]
    public async Task Search_can_be_limited_to_a_place()
    {
        await WaitForScan();
        var index = factory.Services.GetRequiredService<MediaIndex>();
        var id = index.GetFrames().Single(frame => frame.Path == "blue.png").FileId;
        factory.Services.GetRequiredService<DetailsIndex>().Save(
            id, new MediaDetails(new(2023, 1, 1), new GeoPosition(51.05, 3.72)));
        new PlaceNaming(index, "1", () => new GhentFinder()).Update(Cancellation);

        var places = await _client.GetFromJsonAsync<JsonElement>("/api/places", Cancellation);
        var found = await _client.GetFromJsonAsync<JsonElement>("/api/search?place=ghent", Cancellation);
        var place = await _client.GetFromJsonAsync<JsonElement>($"/api/files/{id}/place", Cancellation);
        var unknown = await _client.GetStringAsync("/api/files/999999/place", Cancellation);
        var elsewhere = await _client.GetFromJsonAsync<JsonElement>("/api/search?place=Austria", Cancellation);

        Assert.Equal(
            ["Belgium", "Flanders, Belgium", "Gent, Flanders, Belgium"],
            places.EnumerateArray().Select(place => place.GetProperty("label").GetString()));
        Assert.Equal("blue.png", Assert.Single(found.EnumerateArray()).GetProperty("path").GetString());
        Assert.Equal("Gent, Flanders, Belgium", place.GetProperty("label").GetString());
        Assert.False(place.GetProperty("isEstimated").GetBoolean());
        Assert.Equal("null", unknown);
        Assert.Empty(elsewhere.EnumerateArray());
    }

    [Fact]
    public async Task Thumbnails_fit_the_requested_size_and_are_never_enlarged()
    {
        await WaitForScan();
        var results = await _client.GetFromJsonAsync<JsonElement>("/api/search?query=wide", Cancellation);
        var id = results.EnumerateArray().Single(result => result.GetProperty("path").GetString() == "wide.png")
            .GetProperty("fileId").GetInt64();

        var small = await GetImage($"/api/files/{id}/thumbnail");
        var large = await GetImage($"/api/files/{id}/thumbnail?size=Large");

        Assert.Equal((480u, 240u), (small.Width, small.Height));
        Assert.Equal((1000u, 500u), (large.Width, large.Height));
    }

    [Theory]
    [InlineData("/api/index", "cross-site", HttpStatusCode.Forbidden)]
    [InlineData("/mcp", "cross-site", HttpStatusCode.Forbidden)]
    [InlineData("/api/index", "same-origin", HttpStatusCode.OK)]
    [InlineData("/api/index", "none", HttpStatusCode.OK)]
    [InlineData("/", "cross-site", HttpStatusCode.OK)]
    public async Task Only_requests_from_other_websites_are_refused(string url, string site, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Sec-Fetch-Site", site);

        var response = await _client.SendAsync(request, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("at=-1")]
    [InlineData("at=NaN")]
    [InlineData("size=5")]
    public async Task Invalid_thumbnail_requests_are_refused(string query)
    {
        var response = await _client.GetAsync($"/api/files/1/thumbnail?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/search?kind=Song")]
    [InlineData("/api/search?kind=5")]
    [InlineData("/api/search?offset=-1")]
    [InlineData("/api/search?query=red&limit=0")]
    [InlineData("/api/search?query=red&limit=100000")]
    public async Task Invalid_searches_are_refused(string url)
    {
        var response = await _client.GetAsync(url, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/files/999/content")]
    [InlineData("/api/files/999/thumbnail")]
    [InlineData("/api/files/..%2F..%2Fsecret.txt/content")]
    public async Task Only_indexed_files_are_served(string url)
    {
        var response = await _client.GetAsync(url, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_index_entry_outside_the_media_folder_is_not_served()
    {
        await WaitForScan();
        var index = factory.Services.GetRequiredService<MediaIndex>();
        index.Save([(new MediaFile("../secret.txt", MediaKind.Photo, 1, 1), [new FrameEmbedding(null, [0f, 1f])])]);
        var id = index.GetFrames().Single(frame => frame.Path == "../secret.txt").FileId;

        var response = await _client.GetAsync($"/api/files/{id}/content", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example", HttpStatusCode.Forbidden)]
    [InlineData("http://localhost.evil.example", HttpStatusCode.Forbidden)]
    [InlineData("null", HttpStatusCode.Forbidden)]
    [InlineData("http://localhost:5210", HttpStatusCode.OK)]
    [InlineData("http://127.0.0.1:4200", HttpStatusCode.OK)]
    public async Task Requests_with_another_origin_are_refused(string origin, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/index");
        request.Headers.Add("Origin", origin);

        var response = await _client.SendAsync(request, Cancellation);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Other_host_names_are_refused()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/index");
        request.Headers.Host = "example.com";

        var response = await _client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<MagickImage> GetImage(string url)
    {
        var response = await _client.GetAsync(url, Cancellation);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        return new MagickImage(await response.Content.ReadAsByteArrayAsync(Cancellation));
    }

    private async Task WaitForScan()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var status = await _client.GetFromJsonAsync<JsonElement>("/api/index", Cancellation);
            // Dates are read after the files are searchable, and they change the order of the files.
            if (status.GetProperty("lastResult").ValueKind == JsonValueKind.Object
                && !status.GetProperty("running").GetBoolean())
            {
                return;
            }

            await Task.Delay(100, Cancellation);
        }

        Assert.Fail("The scan did not finish in time.");
    }

    private sealed class GhentFinder : IPlaceFinder
    {
        public Place? FindNearest(double latitude, double longitude) => new(1, "Gent", "Flanders", "Belgium", "Gand,Ghent");
    }
}
