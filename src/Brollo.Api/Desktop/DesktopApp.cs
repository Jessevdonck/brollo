using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Brollo.Api.Desktop;

// Replaces the console window: an icon next to the clock shows that Brollo runs, and a message why it could not start.
public static partial class DesktopApp
{
    private const uint ErrorIcon = 0x10;
    private const uint QuestionWithNoAsDefault = 0x4 | 0x20 | 0x100;
    private const int Yes = 6;

    public static async Task Run(IConfiguration settings, Func<ILoggerProvider, CancellationToken, Task> run)
    {
        var options = BrolloApp.ReadOptions(settings);
        var address = settings["Urls"]!.Split(';')[0];
        Action openPage = options.OpensPage ? () => OpenPage(address) : () => { };
        var logPath = Path.Combine(options.ResolvedDataFolder, "log.txt");
        try
        {
            using var instance = await SingleInstance.Claim(address, () => IsRunningAt(address));

            // Brollo can also run without this instance, such as from the project folder.
            if (instance is null || await IsRunningAt(address))
            {
                openPage();
                return;
            }

            using var log = new LogFile(logPath);
            var updater = new AppUpdater(options.UpdateUrl, log.CreateLogger(nameof(AppUpdater)));
            _ = updater.KeepDownloading();
            using var quit = new CancellationTokenSource();
            using var icon = OperatingSystem.IsWindows()
                ? new TrayIcon(() => OpenPage(address), quit.Cancel)
                : null;
            var app = run(log, quit.Token);
            await OpenPageWhenReady(address, openPage, app);
            await app;
            updater.InstallAfterExit();
        }
        catch (Exception exception)
        {
            ShowError($"Brollo stopped because of a problem.\n\n{exception.Message}\n\nMore details: {logPath}");
        }
    }

    public static bool Ask(string question) =>
        OperatingSystem.IsWindows() && MessageBox(0, question, "Brollo", QuestionWithNoAsDefault) == Yes;

    private static async Task OpenPageWhenReady(string address, Action openPage, Task app)
    {
        while (!app.IsCompleted)
        {
            if (await IsRunningAt(address))
            {
                openPage();
                return;
            }

            await Task.Delay(200);
        }
    }

    private static void OpenPage(string address)
    {
        using var browser = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
    }

    private static async Task<bool> IsRunningAt(string address)
    {
        // Windows takes seconds to report that nothing answers at an address.
        var port = new Uri(address).Port;
        if (!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port))
        {
            return false;
        }

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var library = JsonDocument.Parse(await client.GetStringAsync(new Uri(new Uri(address), "/api/library")));
            return library.RootElement.ValueKind == JsonValueKind.Object
                && library.RootElement.TryGetProperty("knownFolders", out _);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return false;
        }
    }

    private static void ShowError(string message)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = MessageBox(0, message, "Brollo", ErrorIcon);
        }
        else
        {
            Console.Error.WriteLine(message);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(nint owner, string text, string caption, uint type);
}
