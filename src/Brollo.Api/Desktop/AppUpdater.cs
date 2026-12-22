using Velopack;

namespace Brollo.Api.Desktop;

public sealed class AppUpdater(string url, ILogger logger)
{
    private readonly UpdateManager? _manager = url.Length > 0 ? new UpdateManager(url) : null;
    private volatile UpdateInfo? _downloaded;

    // Without internet, Brollo just keeps its version.
    public async Task Download()
    {
        try
        {
            if (_manager is { IsInstalled: true } && await _manager.CheckForUpdatesAsync() is { } update)
            {
                await _manager.DownloadUpdatesAsync(update);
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
