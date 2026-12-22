using System.Globalization;

namespace Brollo.Video;

public sealed class FfmpegStillReader(string ffmpegPath) : IVideoStillReader
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task<byte[]?> ReadAsync(
        string path, TimeSpan timestamp, int maxSize, CancellationToken cancellationToken)
    {
        using var process = FfmpegProcess.Start(ffmpegPath,
        [
            "-ss", timestamp.TotalSeconds.ToString(CultureInfo.InvariantCulture),
            .. FfmpegProcess.SafeInput, "-i", $"file:{path}", "-map", "0:V:0", "-frames:v", "1",
            "-vf", $"scale=w='min({maxSize},iw)':h='min({maxSize},ih)':force_original_aspect_ratio=decrease:out_range=full",
            "-f", "image2pipe", "-c:v", "mjpeg", "-strict", "unofficial", "-q:v", "4", "pipe:1",
        ]);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        try
        {
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            using var image = new MemoryStream();
            await process.StandardOutput.BaseStream.CopyToAsync(image, limit.Token);
            await process.WaitForExitAsync(limit.Token);
            if (process.ExitCode != 0)
            {
                throw new InvalidDataException($"FFmpeg could not read the video: {(await errors).Trim()}");
            }

            return image.Length > 0 ? image.ToArray() : null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IOException("FFmpeg took too long to read a frame.");
        }
        finally
        {
            FfmpegProcess.Stop(process);
        }
    }
}
