using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Brollo.Api.Models;

// Downloads one file, and continues where an earlier download stopped.
public sealed class ModelDownloader(HttpClient client, ILogger<ModelDownloader> logger)
{
    private const int MaxAttempts = 5;

    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(60);

    // Attempts that wait longer each time, so a short break in the connection does not end the download.
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(2);

    public async Task Download(
        ModelFile file, Uri url, string unfinishedPath, string path, Action<long> onProgress,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await Continue(file, url, unfinishedPath, onProgress, cancellationToken);
                break;
            }
            catch (Exception exception) when (IsTemporary(exception, cancellationToken))
            {
                if (attempt == MaxAttempts)
                {
                    throw new DownloadException(
                        "The download stopped. Check your internet connection and try again.", exception);
                }

                logger.LogWarning("Downloading {Name} stopped: {Problem}", file.Name, exception.Message);
                await Task.Delay(RetryDelay * attempt, cancellationToken);
            }
        }

        if (!await IsComplete(file, unfinishedPath, cancellationToken))
        {
            File.Delete(unfinishedPath);
            throw new DownloadException($"{file.Name} did not arrive in one piece. Try again.");
        }

        File.Move(unfinishedPath, path, overwrite: true);
    }

    private async Task Continue(
        ModelFile file, Uri url, string path, Action<long> onProgress, CancellationToken cancellationToken)
    {
        await using var output = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        if (output.Length >= file.Size)
        {
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Range = output.Length > 0 ? new RangeHeaderValue(output.Length, null) : null;
        using var response = await client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new DownloadException($"{file.Name} is not available for download.");
        }

        response.EnsureSuccessStatusCode();

        // Some servers ignore the range and send everything again.
        output.SetLength(response.StatusCode == HttpStatusCode.PartialContent ? output.Length : 0);
        output.Seek(0, SeekOrigin.End);
        await Copy(response, output, file.Size, onProgress, cancellationToken);
    }

    private static async Task Copy(
        HttpResponseMessage response, FileStream output, long size, Action<long> onProgress,
        CancellationToken cancellationToken)
    {
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var buffer = new byte[128 * 1024];
        while (output.Length < size)
        {
            timeout.CancelAfter(ReadTimeout);
            var count = await Read(input, buffer, timeout.Token);
            await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            onProgress(output.Length);
        }
    }

    // A broken connection and a full disk give the same kind of exception, but only the first one can pass.
    private static async Task<int> Read(Stream input, byte[] buffer, CancellationToken cancellationToken)
    {
        try
        {
            var count = await input.ReadAsync(buffer, cancellationToken);
            return count > 0 ? count : throw new EndOfStreamException("The connection was closed too early.");
        }
        catch (IOException exception)
        {
            throw new HttpRequestException(exception.Message, exception);
        }
    }

    private static async Task<bool> IsComplete(ModelFile file, string path, CancellationToken cancellationToken)
    {
        await using var content = File.OpenRead(path);
        return content.Length == file.Size
            && Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken)) == file.Sha256;
    }

    private static bool IsTemporary(Exception exception, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested
        && exception is HttpRequestException or OperationCanceledException;
}
