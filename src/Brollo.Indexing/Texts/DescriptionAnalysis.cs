using Brollo.Descriptions;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Media;
using Brollo.Video;

namespace Brollo.Indexing.Texts;

public sealed class DescriptionAnalysis(
    MediaIndex media, DescriptionIndex index, IVideoStillReader videos, string model, IVideoDescriber describer)
    : IMediaAnalysis
{
    private const int FrameSize = 768;

    public string Name => "descriptions";

    public string Model => model;

    public bool Supports(MediaKind kind) => kind == MediaKind.Video;

    public void Analyze(long fileId, string path, CancellationToken cancellationToken)
    {
        var descriptions = new List<TimedText>();
        IOException? problem = null;
        foreach (var segment in VideoSegment.Split(media.GetTimestamps(fileId).OfType<TimeSpan>()))
        {
            var frames = segment.Frames
                .Select(time => videos.ReadAsync(path, time, FrameSize, cancellationToken).GetAwaiter().GetResult())
                .OfType<byte[]>()
                .ToArray();
            try
            {
                if (frames.Length > 0 && describer.Describe(frames, cancellationToken) is { } text)
                {
                    descriptions.Add(new TimedText(segment.Start, segment.End, text));
                }
            }
            catch (IOException exception)
            {
                problem = exception;
            }
        }

        // The other parts are still useful, and the next run tries the whole video again.
        index.Save(fileId, descriptions);
        if (problem is not null)
        {
            throw new IOException(problem.Message, problem);
        }
    }

    public void Complete(CancellationToken cancellationToken)
    {
    }

    public void Unload() => describer.Unload();
}
