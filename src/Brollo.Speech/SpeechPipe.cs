using System.Runtime.InteropServices;
using System.Text;

namespace Brollo.Speech;

internal static class SpeechPipe
{
    public static void Write(Stream stream, float[] samples)
    {
        stream.Write(BitConverter.GetBytes(samples.Length));
        stream.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
        stream.Flush();
    }

    // Returns null when the other side has closed the stream.
    public static float[]? ReadSamples(Stream stream)
    {
        var length = new byte[sizeof(int)];
        if (stream.ReadAtLeast(length, length.Length, throwOnEndOfStream: false) < length.Length)
        {
            return null;
        }

        var samples = new float[BitConverter.ToInt32(length)];
        var bytes = MemoryMarshal.AsBytes(samples.AsSpan());
        return stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) < bytes.Length ? null : samples;
    }

    public static void Write(Stream stream, RecognizedText[] parts)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(parts.Length);
        foreach (var part in parts)
        {
            writer.Write(part.Start.Ticks);
            writer.Write(part.End.Ticks);
            writer.Write(part.Text);
            writer.Write(part.Probability);
        }
    }

    public static RecognizedText[] ReadTexts(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var parts = new RecognizedText[reader.ReadInt32()];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = new RecognizedText(
                TimeSpan.FromTicks(reader.ReadInt64()), TimeSpan.FromTicks(reader.ReadInt64()),
                reader.ReadString(), reader.ReadSingle());
        }

        return parts;
    }
}
