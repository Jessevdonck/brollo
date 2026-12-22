using Brollo.Embeddings;
using Brollo.Indexing.Media;
using Brollo.Video;

namespace Brollo.Indexing.Scanning;

internal sealed class VideoAnalyzer(
    MediaIndex index, IMediaEmbedder embedder, IVideoFrameReader reader, int batchSize)
{
    public SkippedFile? Analyze(string folder, MediaFile file, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, file.Path);
        try
        {
            // FFmpeg reports a locked file like a broken one, so check that first.
            File.OpenRead(path).Dispose();

            var frames = new FrameSelector();
            foreach (var batch in FrameSampler.Sample(reader.Read(path, cancellationToken)).Chunk(batchSize))
            {
                var embeddings = embedder.EmbedImages(
                    [.. batch.Select(frame => ImagePreprocessor.Normalize(frame.Pixels))]);
                foreach (var (frame, embedding) in batch.Zip(embeddings))
                {
                    frames.Add(frame.Timestamp, embedding);
                }
            }

            if (frames.Selected.Count == 0)
            {
                throw new InvalidDataException("The video has no frames.");
            }

            index.Save([(file, frames.Selected)]);
            return null;
        }
        catch (InvalidDataException exception)
        {
            index.Remove([file.Path]);
            return new SkippedFile(file.Path, exception.Message);
        }
        catch (Exception exception) when (exception
            is IOException or UnauthorizedAccessException or FfmpegMissingException)
        {
            return new SkippedFile(file.Path, exception.Message);
        }
    }
}
