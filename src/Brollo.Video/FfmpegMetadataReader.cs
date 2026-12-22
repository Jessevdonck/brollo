using System.Text;

namespace Brollo.Video;

public sealed class FfmpegMetadataReader(string ffmpegPath) : IVideoMetadataReader
{
    private const int BlockSize = 64 * 1024;

    private readonly FfmpegPipe _pipe = new(ffmpegPath, TimeSpan.FromSeconds(30));

    public IReadOnlyDictionary<string, string> Read(string path, CancellationToken cancellationToken)
    {
        // Without -map_metadata, FFmpeg leaves out creation_time.
        var output = _pipe.Read(
            [.. FfmpegProcess.SafeInput, "-i", $"file:{path}", "-map_metadata", "0", "-f", "ffmetadata"],
            BlockSize,
            cancellationToken);
        return Parse(Encoding.UTF8.GetString([.. output.SelectMany(block => block)]));
    }

    // Every line is key=value, and a backslash comes before special characters. Chapters start with "[CHAPTER]".
    internal static IReadOnlyDictionary<string, string> Parse(string text)
    {
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var (key, value) = ((string?)null, new StringBuilder());
        for (var i = 0; i < text.Length; i++)
        {
            var isLineStart = key is null && value.Length == 0;
            if (text[i] == '[' && isLineStart)
            {
                break;
            }

            if (text[i] == '\\' && i + 1 < text.Length)
            {
                value.Append(text[++i]);
            }
            else if (text[i] == '=' && key is null)
            {
                key = value.ToString();
                value.Clear();
            }
            else if (text[i] == '\n')
            {
                if (key is not null)
                {
                    tags[key] = value.ToString();
                }

                key = null;
                value.Clear();
            }
            else
            {
                value.Append(text[i]);
            }
        }

        return tags;
    }
}
