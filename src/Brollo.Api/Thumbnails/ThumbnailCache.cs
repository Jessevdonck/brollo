using Brollo.Indexing.Media;

namespace Brollo.Api.Thumbnails;

public sealed class ThumbnailCache(ThumbnailCreator creator, ThumbnailStore store)
{
    // Leaves room for the scan and other requests while a page full of thumbnails loads.
    private readonly SemaphoreSlim _slots = new(Math.Max(1, Environment.ProcessorCount / 2));

    // Requests for the same thumbnail always share a lock. Different ones rarely do.
    private readonly SemaphoreSlim[] _locks = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1))];

    public async Task<Stream?> GetAsync(
        long fileId, MediaFile file, string path, ThumbnailView view, CancellationToken cancellationToken)
    {
        var folder = store.FolderFor(fileId, file.ModifiedTicks);
        var target = Path.Combine(folder, view.FileName);
        if (TryOpen(target) is { } cached)
        {
            return cached;
        }

        var sameThumbnail = _locks[(uint)target.GetHashCode() % _locks.Length];
        await sameThumbnail.WaitAsync(cancellationToken);
        try
        {
            if (TryOpen(target) is { } created)
            {
                return created;
            }

            var image = await CreateAsync(path, file.Kind, view, cancellationToken);
            if (image is null)
            {
                return null;
            }

            try
            {
                await WriteAsync(target, image, cancellationToken);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Such as a full disk. The image is still fine, so only the next request has to make it again.
            }

            return new MemoryStream(image, writable: false);
        }
        finally
        {
            sameThumbnail.Release();
        }
    }

    private static FileStream? TryOpen(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            // Without these share modes, opening fails while another request is still renaming the file.
            return new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private async Task<byte[]?> CreateAsync(
        string path, MediaKind kind, ThumbnailView view, CancellationToken cancellationToken)
    {
        await _slots.WaitAsync(cancellationToken);
        try
        {
            return await creator.CreateAsync(path, kind, view, cancellationToken);
        }
        finally
        {
            _slots.Release();
        }
    }

    // Writes to a temporary name first, so another request never sees half a file.
    private static async Task WriteAsync(string target, byte[] image, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = Path.ChangeExtension(target, ".tmp");
        try
        {
            await File.WriteAllBytesAsync(temporary, image, cancellationToken);
            File.Move(temporary, target);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
