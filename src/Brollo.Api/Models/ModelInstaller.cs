using Brollo.Api.Folders;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Models;

public sealed class ModelInstaller(
    ModelCatalog catalog,
    ModelDownloader downloader,
    IAppRestart restart,
    IHostApplicationLifetime lifetime,
    IOptions<LibraryOptions> options,
    ILogger<ModelInstaller> logger) : IDisposable
{
    private readonly Lock _lock = new();
    private CancellationTokenSource? _cancellation;
    private volatile InstallStatus _status = InstallStatus.Idle;

    public InstallStatus Status => _status;

    // Returns null when the download has started, or already runs.
    public string? Start(IReadOnlyCollection<string> partIds)
    {
        lock (_lock)
        {
            if (_status.Running)
            {
                return null;
            }

            var parts = catalog.VisibleParts
                .Where(part => (part.IsRequired || partIds.Contains(part.Id)) && !catalog.IsInstalled(part))
                .ToArray();
            var total = parts.Sum(part => part.Files.Sum(file => file.Size));
            var done = parts.Sum(catalog.GetFinishedBytes);
            if (FindSpaceProblem(parts, total - done) is { } problem)
            {
                return problem;
            }

            _cancellation?.Dispose();
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
            _status = new InstallStatus(true, done, total, null);
            _ = Task.Run(() => Install(parts, _cancellation.Token));
            return null;
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _cancellation?.Cancel();
        }
    }

    public void Dispose() => _cancellation?.Dispose();

    private async Task Install(ModelPart[] parts, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var part in parts)
            {
                foreach (var file in part.Files.Where(file => !File.Exists(catalog.GetPath(part, file))))
                {
                    var others = parts.Sum(catalog.GetFinishedBytes) - catalog.GetFinishedBytes(part, file);
                    await downloader.Download(
                        file,
                        catalog.GetUrl(file),
                        catalog.GetUnfinishedPath(part, file),
                        catalog.GetPath(part, file),
                        bytes => _status = _status with { Done = others + bytes },
                        cancellationToken);
                }
            }

            _status = _status with { Running = false, Done = _status.Total };

            // The app only looks for models when it starts.
            if (options.Value.HasFolder)
            {
                restart.Request(options.Value.MediaFolder);
            }
        }
        catch (OperationCanceledException)
        {
            _status = _status with { Running = false };
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Downloading the models failed");
            var message = exception is DownloadException ? exception.Message : "The models could not be saved. See the log.";
            _status = _status with { Running = false, Error = message };
        }
    }

    private string? FindSpaceProblem(ModelPart[] parts, long needed)
    {
        if (parts.Length == 0 || !OperatingSystem.IsWindows())
        {
            return null;
        }

        var free = new DriveInfo(Path.GetPathRoot(catalog.GetPath(parts[0], parts[0].Files[0]))!).AvailableFreeSpace;
        return free > needed ? null : $"There is not enough free space on the disk. {needed / 1_000_000} MB is needed.";
    }
}
