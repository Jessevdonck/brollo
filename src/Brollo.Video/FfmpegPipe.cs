using System.Diagnostics;

namespace Brollo.Video;

internal sealed class FfmpegPipe(string ffmpegPath, TimeSpan blockTimeout)
{
    // Every block has the given size, except for the last one. An error with the text of emptyWhen only ends the data.
    public IEnumerable<byte[]> Read(
        IEnumerable<string> arguments, int blockSize, CancellationToken cancellationToken, string? emptyWhen = null)
    {
        using var process = FfmpegProcess.Start(ffmpegPath, [.. arguments, "pipe:1"]);
        try
        {
            var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
            while (ReadBlock(process, blockSize, cancellationToken) is { Length: > 0 } block)
            {
                yield return block;
            }

            process.WaitForExit();
            if (process.ExitCode != 0 && (emptyWhen is null || !errors.Result.Contains(emptyWhen)))
            {
                throw new InvalidDataException($"FFmpeg could not read the video: {errors.Result.Trim()}");
            }
        }
        finally
        {
            // Also runs when the caller stops early.
            FfmpegProcess.Stop(process);
        }
    }

    private byte[] ReadBlock(Process process, int blockSize, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(blockTimeout);

        // Stopping the process ends a read that would otherwise wait forever.
        using var registration = limit.Token.Register(() => process.Kill());
        var block = new byte[blockSize];
        var count = process.StandardOutput.BaseStream.ReadAtLeast(block, blockSize, throwOnEndOfStream: false);

        cancellationToken.ThrowIfCancellationRequested();
        if (limit.IsCancellationRequested)
        {
            throw new IOException($"FFmpeg gave no new data within {blockTimeout.TotalSeconds:F0} seconds.");
        }

        return count == blockSize ? block : block[..count];
    }
}
