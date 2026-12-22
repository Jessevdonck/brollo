using System.ComponentModel;
using System.Diagnostics;

namespace Brollo.Video;

internal static class FfmpegProcess
{
    // Stops a playlist disguised as a video from reaching the network.
    public static readonly string[] SafeInput = ["-protocol_whitelist", "file,pipe"];

    public static Process Start(string ffmpegPath, IEnumerable<string> arguments)
    {
        try
        {
            return Process.Start(new ProcessStartInfo(ffmpegPath, ["-v", "error", "-nostdin", .. arguments])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            })!;
        }
        catch (Win32Exception exception)
        {
            throw new FfmpegMissingException(ffmpegPath, exception);
        }
    }

    public static void Stop(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill();
        }

        // Also needed after it exited: only then has Windows released the video.
        process.WaitForExit();
    }
}
