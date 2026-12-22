using Brollo.Api;
using Brollo.Api.Desktop;
using Brollo.Api.Folders;
using Velopack;

var settings = BrolloApp.CreateBuilder(args).Configuration;
var options = BrolloApp.ReadOptions(settings);
if (options.IsDesktopApp)
{
    // The installer also starts the app, for example before it is removed. This call then does not return.
    if (OperatingSystem.IsWindows())
    {
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => DataRemover.AskAndRemove(options.ResolvedDataFolder))
            .Run();
    }

    await DesktopApp.Run(settings, log => Run(args, log));
}
else
{
    await Run(args, log: null);
}

static async Task Run(string[] args, ILoggerProvider? log)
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
        await app.WaitForShutdownAsync();
        folder = restart.Folder;
    }
    while (folder is not null);
}
