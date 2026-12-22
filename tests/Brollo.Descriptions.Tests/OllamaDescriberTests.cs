using System.Net;
using System.Text.Json;

namespace Brollo.Descriptions.Tests;

public sealed class OllamaDescriberTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Images_are_sent_and_the_answer_is_returned()
    {
        var server = new FakeServer(HttpStatusCode.OK, """{"message": {"role": "assistant", "content": " A dog. "}}""");

        var text = Create(server).Describe([[1, 2, 3], [4]], Cancellation);

        Assert.Equal("A dog.", text);
        var request = JsonDocument.Parse(Assert.Single(server.Requests)).RootElement;
        Assert.Equal("small", request.GetProperty("model").GetString());
        Assert.False(request.GetProperty("stream").GetBoolean());
        Assert.Equal(
            ["AQID", "BA=="],
            request.GetProperty("messages")[0].GetProperty("images").EnumerateArray().Select(image => image.GetString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A dog runs on the")]
    public void An_answer_that_is_cut_off_gets_a_second_attempt_with_more_room(string cutOff)
    {
        var server = new FakeServer(HttpStatusCode.OK, Answer(cutOff, "length"), Answer("A dog runs.", "stop"));

        Assert.Equal("A dog runs.", Create(server).Describe([[1]], Cancellation));

        var rooms = server.Requests.Select(request =>
            JsonDocument.Parse(request).RootElement.GetProperty("options").GetProperty("num_predict").GetInt32()).ToArray();
        Assert.Equal(2, rooms.Length);
        Assert.True(rooms[1] > rooms[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("A dog runs on the")]
    public void An_answer_that_never_ends_is_a_problem(string cutOff)
    {
        var describer = Create(new FakeServer(HttpStatusCode.OK, Answer(cutOff, "length")));

        Assert.Throws<IOException>(() => describer.Describe([[1]], Cancellation));
    }

    [Fact]
    public void An_answer_that_is_not_json_is_only_about_this_video()
    {
        var describer = Create(new FakeServer(HttpStatusCode.OK, "<html>"));

        Assert.Throws<IOException>(() => describer.Describe([[1]], Cancellation));
    }

    [Theory]
    [InlineData("vision", false)]
    [InlineData("vision,thinking", true)]
    public void Only_a_model_that_can_think_is_asked_to_think(string capabilities, bool thinks)
    {
        var server = new FakeServer(HttpStatusCode.OK, Answer("A dog.", "stop")) { Capabilities = capabilities };
        var describer = Create(server);

        describer.Describe([[1]], Cancellation);
        describer.Describe([[1]], Cancellation);

        Assert.Equal(2, server.Requests.Count);
        Assert.All(server.Requests, request =>
            Assert.Equal(thinks, JsonDocument.Parse(request).RootElement.TryGetProperty("think", out _)));
        Assert.Equal(1, server.DetailsRequests);
    }

    [Fact]
    public void A_model_that_can_not_see_is_not_used()
    {
        var server = new FakeServer(HttpStatusCode.OK, Answer("A dog.", "stop")) { Capabilities = "completion" };

        var exception = Assert.Throws<DescriberUnavailableException>(
            () => Create(server).Describe([[1]], Cancellation));

        Assert.Contains("can't look at images", exception.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public void An_empty_answer_is_no_description() =>
        Assert.Null(Create(new FakeServer(HttpStatusCode.OK, """{"message": {"role": "assistant", "content": ""}}"""))
            .Describe([[1]], Cancellation));

    [Fact]
    public void A_missing_model_says_how_to_get_it()
    {
        var describer = Create(new FakeServer(HttpStatusCode.NotFound, "{}"));

        var exception = Assert.Throws<DescriberUnavailableException>(() => describer.Describe([[1]], Cancellation));

        Assert.Contains("ollama pull small", exception.Message);
    }

    [Fact]
    public void Ollama_that_can_not_be_reached_is_reported_but_can_be_unloaded()
    {
        var describer = Create(new FakeServer(new HttpRequestException("Refused.")));

        Assert.Throws<DescriberUnavailableException>(() => describer.Describe([[1]], Cancellation));
        describer.Unload();
    }

    [Fact]
    public async Task Unloading_does_not_wait_until_Ollama_is_ready()
    {
        await Task.Run(Create(new BusyServer()).Unload, Cancellation)
            .WaitAsync(TimeSpan.FromSeconds(20), Cancellation);
    }

    [Fact]
    public void Another_problem_is_only_about_this_video()
    {
        var describer = Create(new FakeServer(HttpStatusCode.InternalServerError, "out of memory"));

        Assert.Contains("out of memory", Assert.Throws<IOException>(() => describer.Describe([[1]], Cancellation)).Message);
    }

    private static string Answer(string text, string reason) =>
        JsonSerializer.Serialize(new { message = new { role = "assistant", content = text }, done_reason = reason });

    private static OllamaDescriber Create(HttpMessageHandler server)
    {
        var client = new HttpClient(server) { BaseAddress = new Uri("http://localhost") };
        return new OllamaDescriber(client, new OllamaServer(client, () => null), "small");
    }

    private sealed class BusyServer : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    // Repeats the last answer when there are more requests.
    private sealed class FakeServer(HttpStatusCode status, params string[] answers) : HttpMessageHandler
    {
        private readonly Exception? _error;

        public FakeServer(Exception error)
            : this(HttpStatusCode.OK, "") => _error = error;

        public string Capabilities { get; init; } = "vision,thinking";

        public int DetailsRequests { get; private set; }

        // Without the requests for details of the model.
        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_error is not null)
            {
                throw _error;
            }

            if (request.RequestUri!.AbsolutePath == "/")
            {
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (status == HttpStatusCode.OK && request.RequestUri.AbsolutePath == "/api/show")
            {
                DetailsRequests++;
                var details = JsonSerializer.Serialize(new { capabilities = Capabilities.Split(',') });
                return new HttpResponseMessage(status) { Content = new StringContent(details) };
            }

            Requests.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            var answer = answers[Math.Min(Requests.Count, answers.Length) - 1];
            return new HttpResponseMessage(status) { Content = new StringContent(answer) };
        }
    }
}
