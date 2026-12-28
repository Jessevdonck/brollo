using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Brollo.Api.Desktop;

// Calls the windows and menus of macOS, which only work on the main thread and while its event loop runs.
[SupportedOSPlatform("macos")]
public static partial class MacApp
{
    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";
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

    internal static nint GetClass(string name) => FindClass(name);

    internal static nint ToText(string text) => SendText(FindClass("NSString"), Selector("stringWithUTF8String:"), text);

    internal static nint Selector(string name) => RegisterSelector(name);

    internal static nint Send(nint target, string message) => Send(target, Selector(message));

    internal static nint Send(nint target, string message, nint argument) => Send(target, Selector(message), argument);

    internal static nint Send(nint target, string message, nint first, nint second, nint third) =>
        Send(target, Selector(message), first, second, third);

    internal static nint SendNumber(nint target, string message, double number) =>
        SendNumber(target, Selector(message), number);

    internal static nint SendSize(nint target, string message, double width, double height) =>
        SendSize(target, Selector(message), width, height);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_allocateClassPair", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint CreateClass(nint parent, string name, nint extraBytes);

    [LibraryImport(ObjectiveC, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool AddMethod(nint type, nint selector, nint method, string signature);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_registerClassPair")]
    internal static partial void RegisterClass(nint type);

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
    private static unsafe partial void DispatchAsync(nint queue, nint context, delegate* unmanaged[Cdecl]<nint, void> work);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint FindClass(string name);

    [LibraryImport(ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RegisterSelector(string name);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint argument);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint first, nint second, nint third);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendNumber(nint target, nint selector, double number);

    // On an Apple chip, a size is passed the same way as two separate numbers.
    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendSize(nint target, nint selector, double width, double height);
}
