using System.ComponentModel;
using System.Diagnostics;

namespace Brollo.Descriptions;

// Starts Ollama when it does not run yet, and only stops the one that it started.
public sealed class OllamaServer(HttpClient client, Func<Process?> start) : IDisposable
{
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);

    private Process? _process;
    private IDisposable? _job;

    // Returns null when Ollama is not installed.
    public static Process? StartInstalled(Uri address)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var installed = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama");
        var program = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Path.IsPathFullyQualified)
            .Append(installed)
            .Select(folder => Path.Combine(folder, "ollama.exe"))
            .FirstOrDefault(File.Exists);
        if (program is null)
        {
            return null;
        }

        var info = new ProcessStartInfo(program, "serve")
        {
            CreateNoWindow = true,

            // Otherwise Ollama keeps the folder of Brollo in use.
            WorkingDirectory = Path.GetDirectoryName(program),
        };
        info.Environment["OLLAMA_HOST"] = address.Authority;
        return Process.Start(info);
    }

    public async Task EnsureRunningAsync(CancellationToken cancellationToken)
    {
        if (await AnswersAsync(cancellationToken))
        {
            return;
        }

        Stop();
        try
        {
            _process = start();
            if (OperatingSystem.IsWindows() && _process is not null)
            {
                var job = new ProcessJob();
                job.Add(_process);
                _job = job;
            }
        }
        catch (Win32Exception)
        {
            // The request that follows reports that Ollama can't be reached.
        }

        var waiting = Stopwatch.StartNew();
        while (_process is { HasExited: false } && waiting.Elapsed < StartTimeout && !await AnswersAsync(cancellationToken))
        {
            await Task.Delay(200, cancellationToken);
        }
    }

    public void Dispose() => Stop();

    private void Stop()
    {
        if (_process is null)
        {
            return;
        }

        try
        {
            // The model runs in a process below it.
            _process.Kill(entireProcessTree: true);
        }
        catch (Exception exception) when (exception is AggregateException or Win32Exception)
        {
            // It was already stopping.
        }

        _process.Dispose();
        _process = null;
        _job?.Dispose();
        _job = null;
    }

    private async Task<bool> AnswersAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(AnswerTimeout);
        try
        {
            using var response = await client.GetAsync("/", timeout.Token);
            return true;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Something listens there, but it is busy.
            return true;
        }
    }
}
