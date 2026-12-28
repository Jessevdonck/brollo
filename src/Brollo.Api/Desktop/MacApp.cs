using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static Brollo.Api.Desktop.ObjectiveC;

namespace Brollo.Api.Desktop;

// Calls the windows and menus of macOS, which only work on the main thread and while its event loop runs.
[SupportedOSPlatform("macos")]
public static partial class MacApp
{
    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";
    private const nint NoDockIcon = 1;
    private const nint Chosen = 1;

    private static volatile bool _isRunning;

    public static bool IsRunning => _isRunning;

    // Never returns: the event loop of macOS can't be stopped in a simple way, so the process ends after the work.
    public static void Run(Func<Task> work)
    {
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        var app = Send(GetClass("NSApplication"), "sharedApplication");
        Send(app, "setActivationPolicy:", NoDockIcon);
        _isRunning = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await work();
                Environment.Exit(0);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                Environment.Exit(1);
            }
        });
        Send(app, "run");
    }

    public static unsafe Task<T> OnMainThread<T>(Func<T> action)
    {
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Action work = () =>
        {
            try
            {
                result.SetResult(action());
            }
            catch (Exception exception)
            {
                result.SetException(exception);
            }
        };
        var queue = NativeLibrary.GetExport(NativeLibrary.Load(SystemLibrary), "_dispatch_main_q");
        DispatchAsync(queue, GCHandle.ToIntPtr(GCHandle.Alloc(work)), &RunWork);
        return result.Task;
    }

    public static Task<string?> PickFolder(string title, string? startFolder) => OnMainThread(() =>
    {
        BringToFront();
        var panel = Send(GetClass("NSOpenPanel"), "openPanel");
        Send(panel, "setCanChooseFiles:", 0);
        Send(panel, "setCanChooseDirectories:", 1);
        Send(panel, "setMessage:", ToText(title));

        // Otherwise Brollo can not stop, and the Mac can not turn off, while this window is open.
        Send(panel, "setPreventsApplicationTerminationWhenModal:", 0);
        if (startFolder is not null && Directory.Exists(startFolder))
        {
            Send(panel, "setDirectoryURL:", Send(GetClass("NSURL"), "fileURLWithPath:", ToText(startFolder)));
        }

        return Send(panel, "runModal") == Chosen
            ? Marshal.PtrToStringUTF8(Send(Send(Send(panel, "URL"), "path"), "UTF8String"))
            : null;
    });

    public static Task ShowError(string title, string message) => OnMainThread(() =>
    {
        BringToFront();
        var alert = Send(GetClass("NSAlert"), "new");
        Send(alert, "setMessageText:", ToText(title));
        Send(alert, "setInformativeText:", ToText(message));
        return Send(alert, "runModal");
    });

    // The browser is in front, and a window of Brollo would open behind it.
    private static void BringToFront() =>
        Send(Send(GetClass("NSApplication"), "sharedApplication"), "activateIgnoringOtherApps:", 1);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RunWork(nint context)
    {
        var handle = GCHandle.FromIntPtr(context);
        var work = (Action)handle.Target!;
        handle.Free();
        work();
    }

    [LibraryImport(SystemLibrary, EntryPoint = "dispatch_async_f")]
    private static unsafe partial void DispatchAsync(
        nint queue, nint context, delegate* unmanaged[Cdecl]<nint, void> work);
}
