using Brollo.Api;
using Brollo.Api.Desktop;
using Brollo.Api.Folders;
using Brollo.Speech;
using Velopack;

if (args is [SpeechHost.Argument, var modelPath, var useGpu])
{
    SpeechHost.Run(modelPath, bool.Parse(useGpu));
    return;
}

var settings = BrolloApp.CreateBuilder(args).Configuration;
var options = BrolloApp.ReadOptions(settings);
if (options.IsDesktopApp)
{
    // The installer also starts the app, for example before it is removed. This call then does not return.
    var installer = VelopackApp.Build();
    if (OperatingSystem.IsWindows())
    {
        installer.OnBeforeUninstallFastCallback(_ => DataRemover.AskAndRemove(options));
    }

    installer.Run();

    var desktopApp = () => DesktopApp.Run(settings, (log, quit) => Run(args, log, quit));
    if (OperatingSystem.IsMacOS())
    {
        MacApp.Run(desktopApp);
    }
    else
    {
        await desktopApp();
    }
}
else
{
    await Run(args, log: null, quit: default);
}

static async Task Run(string[] args, ILoggerProvider? log, CancellationToken quit)
{
    string? folder = null;
    do
    {
        var builder = BrolloApp.CreateBuilder(args);
        if (log is not null)
        {
            builder.Logging.AddProvider(log);
        }

        await using var app = BrolloApp.Create(builder, folder);
        var restart = app.Services.GetRequiredService<IAppRestart>();
        await app.StartAsync();
        await app.WaitForShutdownAsync(quit);
        folder = restart.Folder;
    }
    while (folder is not null && !quit.IsCancellationRequested);
}
