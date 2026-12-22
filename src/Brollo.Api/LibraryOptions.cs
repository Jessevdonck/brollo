using System.ComponentModel.DataAnnotations;

namespace Brollo.Api;

public sealed class LibraryOptions
{
    public const string Section = "Library";

    // Empty until someone chooses a folder on the page.
    public string MediaFolder { get; set; } = "";

    public string IndexPath { get; set; } = "";

    // Where Brollo keeps the list of folders and their indexes.
    public string DataFolder { get; set; } = "";

    [Required]
    public string ModelFolder { get; set; } = "";

    public string SpeechModelPath { get; set; } = "";

    public string FaceModelFolder { get; set; } = "";

    public string PlacesFolder { get; set; } = "";

    public string TranslationModelFolder { get; set; } = "";

    // The models that Brollo can download, relative to the folder of the app.
    [Required]
    public string ModelCatalog { get; set; } = "models.json";

    // Where the files in that list are, unless they have their own address.
    [Required]
    public string ModelDownloadUrl { get; set; } = "";

    // A model in Ollama that can look at images. Without a name, videos are not described.
    public string DescriptionModel { get; set; } = "qwen3-vl:4b";

    [Required]
    public string OllamaUrl { get; set; } = "http://127.0.0.1:11434";

    [Required]
    public string FfmpegPath { get; set; } = "ffmpeg";

    public bool UseGpu { get; set; } = true;

    [Range(1, 256)]
    public int BatchSize { get; set; } = 8;

    [Range(-1, 1)]
    public float MinScore { get; set; } = 0.035f;

    // How often finished files become searchable during a scan.
    public TimeSpan RefreshInterval { get; set; } = TimeSpan.FromSeconds(30);

    // Without a value, the app keeps running. The delay leaves time to reload the page.
    public TimeSpan? StopAfterPageCloses { get; set; }

    // Opens the page at the start, and shows a message when the app can't start. For an app without a console window.
    public bool IsDesktopApp { get; set; }

    // Off for a test of the desktop app, so starting it does not open tabs in the browser.
    public bool OpensPage { get; set; } = true;

    // Where an installed app looks for a newer version. Without a value, it does not look.
    public string UpdateUrl { get; set; } = "";

    public bool HasFolder => MediaFolder.Length > 0;

    public string ModelName => Path.GetFileName(Path.TrimEndingDirectorySeparator(ModelFolder));

    // Ends with a separator, so "photos" does not also cover "photos-private".
    public string MediaRoot
    {
        get
        {
            if (!HasFolder)
            {
                return "";
            }

            var folder = Path.GetFullPath(MediaFolder);
            return Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        }
    }

    // Otherwise a scan would find the thumbnails and index them as photos.
    public bool IsIndexOutsideMediaFolder
    {
        get
        {
            var comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return !HasFolder || !Path.GetFullPath(IndexPath).StartsWith(MediaRoot, comparison);
        }
    }

    // Ollama can also run elsewhere, but the videos may not leave this computer.
    public bool DescribesOnThisComputer =>
        Uri.TryCreate(OllamaUrl, UriKind.Absolute, out var url)
        && url.IsLoopback
        && !DescriptionModel.EndsWith("cloud", StringComparison.OrdinalIgnoreCase);

    public string ThumbnailFolder => Path.ChangeExtension(IndexPath, ".thumbnails");

    // Next to the folder of the image model, unless another place was chosen.
    public string ResolvedSpeechModelPath => Path.GetFullPath(SpeechModelPath.Length > 0
        ? SpeechModelPath
        : Path.Combine(ModelFolder, "..", "whisper-large-v3-turbo", "speech.bin"));

    public string ResolvedFaceModelFolder => Path.GetFullPath(FaceModelFolder.Length > 0
        ? FaceModelFolder
        : Path.Combine(ModelFolder, "..", "faces"));

    public string ResolvedPlacesFolder => Path.GetFullPath(PlacesFolder.Length > 0
        ? PlacesFolder
        : Path.Combine(ModelFolder, "..", "places"));

    public string ResolvedTranslationModelFolder => Path.GetFullPath(TranslationModelFolder.Length > 0
        ? TranslationModelFolder
        : Path.Combine(ModelFolder, "..", "translation-nl-en"));

    public string ResolvedDataFolder => Path.GetFullPath(DataFolder.Length > 0
        ? DataFolder
        : GetDefaultDataFolder("Brollo"));

    public static string GetDefaultDataFolder(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
}
