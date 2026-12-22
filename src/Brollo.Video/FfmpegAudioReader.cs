using System.Globalization;
using System.Runtime.InteropServices;

namespace Brollo.Video;

// Works in blocks, because the sound of a long video does not fit in memory.
public sealed class FfmpegAudioReader(string ffmpegPath, TimeSpan? blockLength = null) : IAudioReader
{
    // What FFmpeg reports for a video without sound.
    private const string NoSound = "matches no streams";

    private readonly FfmpegPipe _pipe = new(ffmpegPath, TimeSpan.FromMinutes(2));
    private readonly TimeSpan _blockLength = blockLength ?? TimeSpan.FromMinutes(5);

    public IEnumerable<AudioBlock> Read(string path, CancellationToken cancellationToken = default)
    {
        // The filter adds silence when the sound starts later than the picture, so the times stay right.
        string[] arguments =
        [
            .. FfmpegProcess.SafeInput, "-i", $"file:{path}", "-map", "0:a:0", "-af", "aresample=async=1:first_pts=0",
            "-ac", "1", "-ar", AudioFormat.SampleRate.ToString(CultureInfo.InvariantCulture), "-f", "f32le",
        ];
        var blockSize = (int)(_blockLength.TotalSeconds * AudioFormat.SampleRate) * sizeof(float);
        return _pipe.Read(arguments, blockSize, cancellationToken, emptyWhen: NoSound)
            .Select((bytes, i) => new AudioBlock(i * _blockLength, ToSamples(bytes)));
    }

    private static float[] ToSamples(byte[] bytes) =>
        MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, bytes.Length - (bytes.Length % sizeof(float)))).ToArray();
}
