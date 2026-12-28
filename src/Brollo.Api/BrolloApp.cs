using System.Text.Json.Serialization;
using Brollo.Api.Assistants;
using Brollo.Api.Endpoints;
using Brollo.Api.Folders;
using Brollo.Api.Indexing;
using Brollo.Api.Models;
using Brollo.Api.Pages;
using Brollo.Api.Search;
using Brollo.Api.Thumbnails;
using Brollo.Embeddings;
using Brollo.Indexing.Details;
using Brollo.Indexing.Media;
using Brollo.Indexing.People;
using Brollo.Indexing.Places;
using Brollo.Indexing.Texts;
using Brollo.Translation;
using Brollo.Video;
using Microsoft.Extensions.Options;

namespace Brollo.Api;

public static class BrolloApp
{
    // Where a published app has its page and settings: next to it, or in the folder that macOS has for them.
    public static string? PublishedFolder { get; } =
        new[] { AppContext.BaseDirectory, Path.GetFullPath("../Resources", AppContext.BaseDirectory) }
            .FirstOrDefault(folder => File.Exists(Path.Combine(folder, "wwwroot", "index.html")));

    public static WebApplicationBuilder CreateBuilder(string[] args)
    {
        // A published app can be started from any folder.
        return WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = PublishedFolder,
        });
    }

    public static LibraryOptions ReadOptions(IConfiguration configuration) =>
        configuration.GetSection(LibraryOptions.Section).Get<LibraryOptions>() ?? new LibraryOptions();

    // The folder is the one that was chosen on the page, or null when the app has just started.
    public static WebApplication Create(WebApplicationBuilder builder, string? folder)
    {
        var library = ReadOptions(builder.Configuration);
        if (library.DataFolder.Length == 0)
        {
            FormerDataFolder.Copy(
                LibraryOptions.GetDefaultDataFolder(FormerDataFolder.Name), library.ResolvedDataFolder);
        }

        var folders = new FolderList(library.ResolvedDataFolder);
        FolderSelector.Apply(library, folders, folder);
        library.ModelFolder = ModelFolderFinder.Find(
            library.ModelFolder, library.ResolvedDataFolder, builder.Environment.ContentRootPath);

        // The installer puts FFmpeg next to the app. Otherwise it is a program on the PATH.
        var ownFfmpeg = Path.GetFullPath(library.FfmpegPath, builder.Environment.ContentRootPath);
        library.FfmpegPath = File.Exists(ownFfmpeg) ? ownFfmpeg : library.FfmpegPath;

        var models = ModelCatalog.Load(
            Path.GetFullPath(library.ModelCatalog, builder.Environment.ContentRootPath), library);

        // Without a folder there is no index, and without models nothing to search it with.
        var canSearch = library.HasFolder && models.CanSearch;

        builder.Services.AddOptions<LibraryOptions>()
            .BindConfiguration(LibraryOptions.Section)
            .PostConfigure(options =>
            {
                options.MediaFolder = library.MediaFolder;
                options.IndexPath = library.IndexPath;
                options.ModelFolder = library.ModelFolder;
                options.FfmpegPath = library.FfmpegPath;
            })
            .ValidateDataAnnotations()
            .Validate(
                options => !options.HasFolder || Directory.Exists(options.MediaFolder),
                "Library:MediaFolder must be an existing folder.")
            .Validate(
                options => options.IsIndexOutsideMediaFolder,
                "The index cannot be inside the media folder. Set Library:IndexPath to a file somewhere else.")
            .Validate(
                options => options.DescribesOnThisComputer,
                "Library:OllamaUrl must be an address on this computer, and Library:DescriptionModel a model that runs on it.")
            .ValidateOnStart();

        // Someone who is still watching a video in another tab does not keep the app from opening another folder.
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(3));
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.Converters.Add(new SecondsJsonConverter());
        });
        builder.Services.AddProblemDetails();

        builder.Services.AddSingleton(services =>
        {
            var options = services.GetRequiredService<IOptions<LibraryOptions>>().Value;
            return new MediaIndex(options.IndexPath, options.ModelName);
        });
        builder.Services.AddSingleton<IMediaEmbedder>(services =>
        {
            var options = services.GetRequiredService<IOptions<LibraryOptions>>().Value;
            return new ModelEmbedder(
                options.ModelFolder, options.UseGpu, services.GetRequiredService<ILogger<ModelEmbedder>>());
        });
        builder.Services.AddSingleton<QueryEmbedder>();
        builder.Services.AddSingleton<IVideoFrameReader>(services => new FfmpegFrameReader(
            services.GetRequiredService<IOptions<LibraryOptions>>().Value.FfmpegPath, ImagePreprocessor.Size));
        builder.Services.AddSingleton<IVideoStillReader>(services =>
            new FfmpegStillReader(services.GetRequiredService<IOptions<LibraryOptions>>().Value.FfmpegPath));
        builder.Services.AddSingleton<IAudioReader>(services =>
            new FfmpegAudioReader(services.GetRequiredService<IOptions<LibraryOptions>>().Value.FfmpegPath));
        builder.Services.AddSingleton<IVideoMetadataReader>(services =>
            new FfmpegMetadataReader(services.GetRequiredService<IOptions<LibraryOptions>>().Value.FfmpegPath));
        builder.Services.AddSingleton<DetailsIndex>();
        builder.Services.AddSingleton<PlaceIndex>();
        builder.Services.AddSingleton<SpeechIndex>();
        builder.Services.AddSingleton<DescriptionIndex>();
        builder.Services.AddSingleton<FaceIndex>();
        builder.Services.AddSingleton<PersonIndex>();
        builder.Services.AddSingleton<PersonGrouping>();
        builder.Services.AddSingleton<MediaAnalyses>();
        builder.Services.AddSingleton(services => services.GetRequiredService<MediaAnalyses>().Create());
        builder.Services.AddSingleton<MediaLocator>();
        builder.Services.AddSingleton<ThumbnailStore>();
        builder.Services.AddSingleton<ThumbnailCreator>();
        builder.Services.AddSingleton<ThumbnailCache>();
        builder.Services.AddSingleton<ThumbnailSender>();
        builder.Services.AddSingleton(services => new FrameLibrary(
            services.GetRequiredService<MediaIndex>(),
            services.GetRequiredService<IOptions<LibraryOptions>>().Value.RefreshInterval,
            TimeProvider.System));
        builder.Services.AddSingleton<FileBrowser>();
        builder.Services.AddSingleton<FileFilter>();
        builder.Services.AddSingleton<NameFinder>();
        builder.Services.AddSingleton<ITranslator, OptionalTranslator>();
        builder.Services.AddSingleton<SearchLibrary>();
        builder.Services.AddSingleton<IndexingWorker>();
        if (canSearch)
        {
            builder.Services.AddHostedService(services => services.GetRequiredService<IndexingWorker>());
        }

        builder.Services.AddSingleton(models);
        builder.Services.AddSingleton<ModelInstaller>();
        builder.Services.AddHttpClient<ModelDownloader>(client => client.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.AddSingleton(folders);
        builder.Services.AddSingleton<FolderBrowser>();
        builder.Services.AddSingleton<FolderChecker>();
        builder.Services.AddSingleton<IFolderOpener, FolderOpener>();
        builder.Services.AddSingleton<IFolderPicker, FolderPicker>();
        builder.Services.AddSingleton<IAppRestart, AppRestart>();
        builder.Services.AddSingleton<OpenPages>();
        builder.Services.AddMcpServer().WithHttpTransport().WithTools<MediaTools>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/mcp"),
            branch => branch.UseMiddleware<CrossSiteGuard>());
        app.UseWebSockets();
        app.UseDefaultFiles();

        // The page names its scripts, so an old copy of it stops working after an update.
        var staticFiles = new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                if (context.File.Name == "index.html")
                {
                    context.Context.Response.Headers.CacheControl = "no-cache";
                }
            },
        };
        app.UseStaticFiles(staticFiles);

        var api = app.MapGroup("/api");
        api.MapLibrary();
        api.MapPage();
        api.MapModels();

        if (canSearch)
        {
            api.MapSearch();
            api.MapFiles();
            api.MapPeople();
            api.MapGet("/places", (PlaceIndex places) => places.GetPlaces());
            api.MapIndex();
            app.MapMcp("/mcp");
        }

        api.MapFallback(() => TypedResults.NotFound());

        // The page itself knows addresses such as /people.
        app.MapFallbackToFile("index.html", staticFiles);

        return app;
    }
}
