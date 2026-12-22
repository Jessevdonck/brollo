using Velopack;

namespace Brollo.Api.Desktop;

public sealed class AppUpdater(string url, ILogger logger)
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);

    private readonly UpdateManager? _manager = url.Length > 0 ? new UpdateManager(url) : null;
    private volatile UpdateInfo? _downloaded;

    // Brollo can run for days, so it does not only look at the start.
    public async Task KeepDownloading()
    {
        while (_manager is { IsInstalled: true } && _downloaded is null)
        {
            await Download(_manager);
            await Task.Delay(Interval);
        }
    }

    // Without internet, Brollo just keeps its version.
    private async Task Download(UpdateManager manager)
    {
        try
        {
            if (await manager.CheckForUpdatesAsync() is { } update)
            {
                await manager.DownloadUpdatesAsync(update);
                _downloaded = update;
                logger.LogInformation("Version {Version} is installed when Brollo stops.", update.TargetFullRelease.Version);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning("Looking for a newer version failed: {Problem}", exception.Message);
        }
    }

    public void InstallAfterExit()
    {
        if (_downloaded is { } update)
        {
            _manager!.WaitExitThenApplyUpdates(update, silent: true, restart: false);
        }
    }
}
