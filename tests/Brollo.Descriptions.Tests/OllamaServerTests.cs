using System.Diagnostics;
using System.Net;

namespace Brollo.Descriptions.Tests;

public sealed class OllamaServerTests : IDisposable
{
    private readonly FakeOllama _ollama = new();
    private readonly HttpClient _client;
    private readonly List<Process> _started = [];

    public OllamaServerTests() => _client = new HttpClient(_ollama) { BaseAddress = new Uri("http://localhost") };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        foreach (var process in _started)
        {
            process.Kill(entireProcessTree: true);
            process.Dispose();
        }
    }

    [Fact]
    public async Task Ollama_that_was_started_here_is_stopped_again()
    {
        using var server = new OllamaServer(_client, Start);

        await server.EnsureRunningAsync(Cancellation);
        await server.EnsureRunningAsync(Cancellation);

        var process = Assert.Single(_started);
        Assert.False(process.HasExited);
        server.Dispose();
        await process.WaitForExitAsync(Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
    }

    [Fact]
    public async Task Ollama_that_already_ran_is_left_alone()
    {
        _ollama.Answers = true;
        using var server = new OllamaServer(_client, Start);

        await server.EnsureRunningAsync(Cancellation);

        Assert.Empty(_started);
    }

    [Fact]
    public async Task Without_Ollama_nothing_is_started()
    {
        using var server = new OllamaServer(_client, () => null);

        await server.EnsureRunningAsync(Cancellation);
    }

    [Fact]
    public async Task A_process_in_a_job_ends_with_the_job()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows has jobs.");
            return;
        }

        using var process = Start();
        var job = new ProcessJob();
        job.Add(process);
        Assert.False(process.HasExited);

        job.Dispose();

        await process.WaitForExitAsync(Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
    }

    // Another process that runs for a while. The test keeps its own handle to it.
    private Process Start()
    {
        _ollama.Answers = true;
        var process = OperatingSystem.IsWindows()
            ? Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1") { CreateNoWindow = true })!
            : Process.Start("sleep", "60");
        _started.Add(Process.GetProcessById(process.Id));
        return process;
    }

    private sealed class FakeOllama : HttpMessageHandler
    {
        public bool Answers { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Answers
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))
                : throw new HttpRequestException("Refused.");
    }
}
