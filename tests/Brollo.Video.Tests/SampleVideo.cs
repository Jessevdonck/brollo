using System.ComponentModel;
using System.Diagnostics;

namespace Brollo.Video.Tests;

// Two seconds of red, then two seconds of blue, 64 by 48 pixels.
internal sealed class SampleVideo : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public string Path => System.IO.Path.Combine(_root, "red then blue.mp4");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    public void Create(params string[] outputOptions)
    {
        var exitCode = RunFfmpeg([
            "-v", "error",
            "-f", "lavfi", "-i", "color=red:s=64x48:d=2:r=10",
            "-f", "lavfi", "-i", "color=blue:s=64x48:d=2:r=10",
            "-filter_complex", "concat", "-pix_fmt", "yuv420p", .. outputOptions, Path]);
        Assert.Equal(0, exitCode);
    }

    public void CreateWithSound(int seconds, int soundDelay = 0)
    {
        var exitCode = RunFfmpeg(
            "-v", "error",
            "-f", "lavfi", "-i", $"color=red:s=64x48:d={seconds}:r=10",
            "-itsoffset", $"{soundDelay}",
            "-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds - soundDelay}",
            "-pix_fmt", "yuv420p", Path);
        Assert.Equal(0, exitCode);
    }

    public static void SkipWithoutFfmpeg() => RunFfmpeg("-version");

    private static int RunFfmpeg(params string[] arguments)
    {
        try
        {
            using var process = Process.Start(
                new ProcessStartInfo("ffmpeg", arguments) { RedirectStandardOutput = true })!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            Assert.Skip("FFmpeg is not installed.");
            throw;
        }
    }
}
