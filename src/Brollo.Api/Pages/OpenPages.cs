using Microsoft.Extensions.Options;

namespace Brollo.Api.Pages;

// Stops the app after the last page was closed, when the settings ask for that.
public sealed class OpenPages(
    IOptions<LibraryOptions> options, IHostApplicationLifetime lifetime, ILogger<OpenPages> logger) : IDisposable
{
    private readonly Lock _lock = new();
    private int _count;
    private Timer? _stopTimer;

    public void Add()
    {
        lock (_lock)
        {
            _count++;
            CancelStop();
        }
    }

    // A browser can also drop the connection of a tab that is still there, to save memory. That does not stop the app.
    public void Remove(bool closedByUser)
    {
        lock (_lock)
        {
            _count--;
            if (closedByUser && _count == 0 && options.Value.StopAfterPageCloses is { } delay)
            {
                CancelStop();
                _stopTimer = new Timer(_ => StopIfClosed(), null, delay, Timeout.InfiniteTimeSpan);
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            CancelStop();
        }
    }

    private void StopIfClosed()
    {
        lock (_lock)
        {
            if (_count > 0 || _stopTimer is null)
            {
                return;
            }
        }

        logger.LogInformation("The page was closed, so Brollo stops.");
        lifetime.StopApplication();
    }

    private void CancelStop()
    {
        _stopTimer?.Dispose();
        _stopTimer = null;
    }
}
