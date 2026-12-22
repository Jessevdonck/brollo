using Brollo.Api.Folders;
using Brollo.Embeddings;
using Brollo.Translation;
using ImageMagick;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Brollo.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Directory.CreateTempSubdirectory("brollo-").FullName;

    public string MediaFolder => Path.Combine(_root, "media");

    public string DataFolder => Path.Combine(_root, "data");

    public FakeRestart Restart { get; } = new();

    public FakeFolderOpener FolderOpener { get; } = new();

    public FakeFolderPicker FolderPicker { get; } = new();

    public ApiFactory()
    {
        var media = Directory.CreateDirectory(MediaFolder).FullName;
        using var red = new MagickImage(MagickColors.Red, 20, 20);
        red.Write(Path.Combine(media, "red.png"));
        using var blue = new MagickImage(MagickColors.Blue, 20, 20);
        blue.Write(Path.Combine(media, "blue.png"));
        using var wide = new MagickImage(MagickColors.Blue, 1000, 500);
        wide.Write(Path.Combine(media, "wide.png"));
        var page = Directory.CreateDirectory(Path.Combine(_root, "page")).FullName;
        File.WriteAllText(Path.Combine(page, "index.html"), "the page");
        File.WriteAllText(Path.Combine(_root, "models.json"), "[]");
        File.WriteAllText(Path.Combine(_root, "secret.txt"), "not part of the library");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // In development, the server finds the built page instead of this one.
        builder.UseEnvironment("Production");
        builder.UseWebRoot(Path.Combine(_root, "page"));
        builder.UseSetting("Library:MediaFolder", MediaFolder);
        builder.UseSetting("Library:IndexPath", Path.Combine(_root, "index.db"));
        builder.UseSetting("Library:DataFolder", DataFolder);
        builder.UseSetting("Library:DescriptionModel", "");
        builder.UseSetting("Library:ModelCatalog", Path.Combine(_root, "models.json"));
        builder.UseSetting("Library:FaceModelFolder", Path.Combine(_root, "no-models"));
        builder.UseSetting("Library:PlacesFolder", Path.Combine(_root, "no-places"));
        builder.UseSetting("Library:SpeechModelPath", Path.Combine(_root, "no-model.bin"));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IMediaEmbedder, ColorEmbedder>();
            services.AddSingleton<IAppRestart>(Restart);
            services.AddSingleton<IFolderOpener>(FolderOpener);
            services.AddSingleton<IFolderPicker>(FolderPicker);
            services.AddSingleton<ITranslator, OneWordTranslator>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // The test server can't start a second time, so this only remembers the request.
    public sealed class FakeRestart : IAppRestart
    {
        private readonly TaskCompletionSource<string> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string? Folder => null;

        public Task<string> Request => _request.Task;

        public string? Requested => _request.Task.IsCompleted ? _request.Task.Result : null;

        void IAppRestart.Request(string folder) => _request.TrySetResult(folder);
    }

    public sealed class FakeFolderOpener : IFolderOpener
    {
        public string? Shown { get; private set; }

        public void ShowFile(string path) => Shown = path;
    }

    public sealed class FakeFolderPicker : IFolderPicker
    {
        public bool IsAvailable { get; set; } = true;

        public Task<string?> Pick(string? startFolder) =>
            Task.FromResult(startFolder is null ? null : Path.Combine(startFolder, "chosen"));
    }

    private sealed class OneWordTranslator : ITranslator
    {
        public string Translate(string text) => text.Replace("rood", "red").Replace("rennende honden", "running dogs");
    }

    private sealed class ColorEmbedder : IMediaEmbedder
    {
        public float[][] EmbedImages(float[][] images) =>
            [.. images.Select(image => image[0] > 0 ? new[] { 1f, 0f } : [0f, 1f])];

        public float[] EmbedText(string text) =>
            QueryEmbedder.NeutralTexts.Contains(text) ? [0f, 0f] : text == "red" ? [1f, 0f] : [0f, 1f];

        public void UnloadImageModel()
        {
        }
    }
}
