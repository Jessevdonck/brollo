using Brollo.Api.Indexing;

namespace Brollo.Api.Folders;

// Everything in the app works on one index. A new start is safer than replacing that index during a scan or a search.
public sealed class AppRestart(IEnumerable<IHostedService> services, IHostApplicationLifetime lifetime) : IAppRestart
{
    private volatile string? _folder;

    public string? Folder => _folder;

    public void Request(string folder)
    {
        _folder = folder;
        _ = Task.Run(StopAsync);
    }

    private async Task StopAsync()
    {
        foreach (var worker in services.OfType<IndexingWorker>())
        {
            await worker.StopAsync(CancellationToken.None);
        }

        lifetime.StopApplication();
    }
}
