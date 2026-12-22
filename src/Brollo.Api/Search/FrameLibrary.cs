using Brollo.Indexing.Media;
using Brollo.Search;

namespace Brollo.Api.Search;

// Keeps a snapshot of the frames in memory, so a running scan never blocks a search.
public sealed class FrameLibrary(MediaIndex index, TimeSpan refreshInterval, TimeProvider time)
{
    private volatile MediaSearch _current = new(new InMemoryFrameSearch([]));
    private TimeSpan _lastDuration;
    private long _lastReload;

    public MediaSearch Current => _current;

    public void Reload()
    {
        var start = time.GetTimestamp();
        _current = new MediaSearch(new InMemoryFrameSearch(index.GetFrames()));
        _lastReload = time.GetTimestamp();
        _lastDuration = time.GetElapsedTime(start, _lastReload);
    }

    // A reload reads every frame, so a large library waits longer to keep the scan fast.
    public void ReloadIfDue()
    {
        var sinceReload = time.GetElapsedTime(_lastReload);
        if (sinceReload >= refreshInterval && sinceReload >= _lastDuration * 20)
        {
            Reload();
        }
    }
}
