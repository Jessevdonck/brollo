using Brollo.Descriptions;
using Brollo.Faces;
using Brollo.Indexing.Analyses;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using Brollo.Places;
using Brollo.Speech;
using Brollo.Video;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Indexing;

// The analyses that run after the photos and videos are searchable. Most are optional: they need their own files.
public sealed partial class MediaAnalyses(
    MediaIndex index,
    DetailsIndex details,
    SpeechIndex speech,
    DescriptionIndex descriptions,
    FaceIndex faces,
    PersonGrouping people,
    IVideoMetadataReader metadataReader,
    IAudioReader audioReader,
    IVideoStillReader stillReader,
    IOptions<LibraryOptions> options,
    ILogger<MediaAnalyses> logger) : IDisposable
{
    private const string FaceModel = "blazeface-full-range-auraface-v1";

    // On a slow computer, one answer can take minutes.
    private static readonly TimeSpan DescriptionTimeout = TimeSpan.FromMinutes(15);

    // Not Environment.ProcessPath, because that is another program in the tests and with "dotnet Brollo.Api.dll".
    private static readonly string AppPath = Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "Brollo.Api.exe" : "Brollo.Api");

    private OllamaServer? _ollama;

    // The fastest ones go first.
    public IReadOnlyList<IMediaAnalysis> Create() =>
        [.. new[]
        {
            new DetailsAnalysis(details, metadataReader, CreatePlaceNaming()),
            CreateFaceAnalysis(),
            CreateSpeechAnalysis(),
            CreateDescriptionAnalysis(),
        }.OfType<IMediaAnalysis>()];

    public void Dispose() => _ollama?.Dispose();

    private PlaceNaming? CreatePlaceNaming()
    {
        var folder = options.Value.ResolvedPlacesFolder;
        if (!PlaceFinder.CanLoad(folder))
        {
            LogMissingFiles("Places", folder);
            return null;
        }

        return new PlaceNaming(index, PlaceFinder.GetVersion(folder), () => PlaceFinder.Load(folder));
    }

    private IMediaAnalysis? CreateFaceAnalysis()
    {
        var folder = options.Value.ResolvedFaceModelFolder;
        var detector = Path.Combine(folder, "face-detector-full-range.onnx");
        var encoder = Path.Combine(folder, "face-encoder.onnx");
        if (!File.Exists(detector) || !File.Exists(encoder))
        {
            LogMissingFiles("People", folder);
            return null;
        }

        return new FaceAnalysis(
            index, faces, people, stillReader, FaceModel, () => new FaceRecognizer(detector, encoder));
    }

    private IMediaAnalysis? CreateSpeechAnalysis()
    {
        var path = options.Value.ResolvedSpeechModelPath;
        if (!File.Exists(path))
        {
            LogMissingFiles("Speech", path);
            return null;
        }

        var name = Path.GetFileName(Path.GetDirectoryName(path))!;
        return new SpeechAnalysis(speech, audioReader, name, () => new FallbackRecognizer(
            useGpu => new SpeechProcess(AppPath, [SpeechHost.Argument, path, useGpu.ToString()]),
            options.Value.UseGpu,
            LogSpeechFallback,
            TimeProvider.System));
    }

    private IMediaAnalysis? CreateDescriptionAnalysis()
    {
        var model = options.Value.DescriptionModel;
        if (model.Length == 0)
        {
            return null;
        }

        // A proxy or a redirect could send images to another computer.
        var client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(options.Value.OllamaUrl),
            Timeout = DescriptionTimeout,
        };
        _ollama = new OllamaServer(client, () => OllamaServer.StartInstalled(client.BaseAddress));
        var describer = new OllamaDescriber(client, _ollama, model);
        return new DescriptionAnalysis(index, descriptions, stillReader, model, describer);
    }

    [LoggerMessage(LogLevel.Warning, "Speech is recognized on the CPU for a while, because the graphics card failed. {Reason}")]
    private partial void LogSpeechFallback(string reason);

    [LoggerMessage(LogLevel.Warning, "{Subject} can't be searched, because files are missing at {Path}. See docs/optional-features.md.")]
    private partial void LogMissingFiles(string subject, string path);
}
