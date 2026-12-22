using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using ImageMagick;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Brollo.Api.Tests;

public sealed class MediaToolsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_assistant_can_find_a_file_and_look_at_it()
    {
        await using var assistant = await Connect();
        var index = factory.Services.GetRequiredService<MediaIndex>();
        var id = index.GetFrames().Single(frame => frame.Path == "wide.png").FileId;
        factory.Services.GetRequiredService<DetailsIndex>().Save(
            id, new MediaDetails(new(2024, 7, 31, 20, 0, 0), new GeoPosition(51.05, 3.72)));
        factory.Services.GetRequiredService<SpeechIndex>().Save(
            id, [new TimedText(TimeSpan.FromSeconds(75), TimeSpan.FromSeconds(80), "Welcome to the harbor")]);

        var found = await Call(assistant, "search_media", new() { ["from"] = "2024-07-31", ["to"] = "2024-07-31" });
        var info = await Call(assistant, "get_media", new() { ["id"] = id });
        var elsewhere = await Call(assistant, "search_media", new() { ["place"] = "Belgium" });
        var view = await Call(assistant, "view_media", new() { ["id"] = id });

        Assert.Contains("wide.png", TextOf(found));
        Assert.Contains("\"2024-07-31T20:00:00\"", TextOf(found));
        Assert.Contains("Welcome to the harbor", TextOf(info));
        Assert.Contains("51.05", TextOf(info));
        Assert.DoesNotContain("wide.png", TextOf(elsewhere));
        using var image = new MagickImage(Assert.IsType<ImageContentBlock>(Assert.Single(view.Content)).DecodedData.Span);
        Assert.Equal(480u, image.Width);
    }

    [Fact]
    public async Task A_long_video_is_read_in_parts()
    {
        await using var assistant = await Connect();
        var id = factory.Services.GetRequiredService<MediaIndex>().GetFrames()
            .Single(frame => frame.Path == "red.png").FileId;
        factory.Services.GetRequiredService<SpeechIndex>().Save(id, Enumerable.Range(0, 250).Select(
            second => new TimedText(TimeSpan.FromSeconds(second), TimeSpan.FromSeconds(second + 1), $"Word {second}.")));
        factory.Services.GetRequiredService<DescriptionIndex>().Save(id, [
            new TimedText(TimeSpan.Zero, TimeSpan.FromSeconds(119), "A dog."),
            new TimedText(TimeSpan.FromSeconds(220), TimeSpan.FromSeconds(249), "A cat.")]);

        var first = (await Call(assistant, "get_media", new() { ["id"] = id })).StructuredContent!.Value;
        var continuesAt = first.GetProperty("continuesAt").GetDouble();
        var second = (await Call(
            assistant, "get_media", new() { ["id"] = id, ["fromSeconds"] = continuesAt })).StructuredContent!.Value;

        Assert.Equal(200, continuesAt);
        Assert.Equal((200, 1), (Count(first, "speech"), Count(first, "descriptions")));
        Assert.Equal((50, 1), (Count(second, "speech"), Count(second, "descriptions")));
        Assert.Equal(JsonValueKind.Null, second.GetProperty("continuesAt").ValueKind);

        static int Count(JsonElement info, string texts) => info.GetProperty(texts).GetArrayLength();
    }

    [Fact]
    public async Task Tools_only_read_and_explain_what_is_wrong()
    {
        await using var assistant = await Connect();

        var tools = await assistant.ListToolsAsync(cancellationToken: Cancellation);
        var tooLong = await Call(assistant, "search_media", new() { ["query"] = new string('a', 501) });
        var wrongDay = await Call(assistant, "search_media", new() { ["from"] = "last summer" });
        var tooMany = await Call(assistant, "list_places", new() { ["limit"] = 201 });
        var missing = await Call(assistant, "get_media", new() { ["id"] = 12345 });

        Assert.Equal(["get_media", "list_people", "list_places", "search_media", "view_media"], tools.Select(tool => tool.Name).Order());
        Assert.All(tools, tool => Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint));
        Assert.True(tooLong.IsError);
        Assert.Contains("500 characters at most", TextOf(tooLong));
        Assert.True(wrongDay.IsError);
        Assert.Contains("2024-07-31", TextOf(wrongDay));
        Assert.Contains("between 1 and 200", TextOf(tooMany));
        Assert.True(missing.IsError);
        Assert.Contains("12345", TextOf(missing));
    }

    [Fact]
    public async Task A_date_is_not_described_as_one_with_a_time_zone()
    {
        await using var assistant = await Connect();

        var tools = await assistant.ListToolsAsync(cancellationToken: Cancellation);

        Assert.DoesNotContain("date-time", string.Concat(tools.Select(tool => tool.ReturnJsonSchema?.GetRawText())));
    }

    [Fact]
    public async Task The_extension_knows_the_same_tools()
    {
        await using var assistant = await Connect();
        var tools = await assistant.ListToolsAsync(cancellationToken: Cancellation);
        var file = Path.Combine(SourceFolder(), "..", "..", "tools", "extension", "tools.json");
        var bundled = JsonNode.Parse(await File.ReadAllTextAsync(file, Cancellation))!.AsArray();

        Assert.Equal(tools.Count, bundled.Count);
        Assert.All(tools, tool =>
        {
            var copy = bundled.Single(copy => copy!["name"]!.GetValue<string>() == tool.Name)!;
            Assert.Equal(tool.Description, copy["description"]!.GetValue<string>());
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(tool.JsonSchema.GetRawText()), copy["inputSchema"]));
        });

        static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }

    private static string TextOf(CallToolResult result) =>
        string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private static async Task<CallToolResult> Call(
        McpClient assistant, string tool, Dictionary<string, object?> arguments) =>
        await assistant.CallToolAsync(tool, arguments, cancellationToken: Cancellation);

    private async Task<McpClient> Connect()
    {
        var client = factory.CreateClient();
        while ((await client.GetStringAsync("/api/index", Cancellation)).Contains("\"lastResult\":null"))
        {
            await Task.Delay(50, Cancellation);
        }

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(client.BaseAddress!, "/mcp") }, client);

        // By default the client gives up on its first request after 5 seconds, which a busy computer can need.
        var options = new McpClientOptions { DiscoverProbeTimeout = Timeout.InfiniteTimeSpan };
        return await McpClient.CreateAsync(transport, options, cancellationToken: Cancellation);
    }
}
