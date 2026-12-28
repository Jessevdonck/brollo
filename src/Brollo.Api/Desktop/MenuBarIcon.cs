using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static Brollo.Api.Desktop.ObjectiveC;

namespace Brollo.Api.Desktop;

// The icon in the menu bar of macOS, with a menu to open the page or stop the app.
[SupportedOSPlatform("macos")]
public static unsafe class MenuBarIcon
{
    private const double SquareLength = -2;
    private const double IconSize = 18;
    private const nint TerminateLater = 2;

    // macOS calls static methods, and there is one icon.
    private static Action _open = () => { };
    private static Action _quit = () => { };

    // Stays until the process ends. Waiting to remove it would take as long as the folder window is open.
    public static void Show(string iconPath, Action open, Action quit)
    {
        _open = open;
        _quit = quit;
        _ = MacApp.OnMainThread(() => Create(iconPath));
    }

    private static nint Create(string iconPath)
    {
        var handler = Send(CreateHandlerClass(), "new");
        Send(Send(GetClass("NSApplication"), "sharedApplication"), "setDelegate:", handler);

        var menu = Send(GetClass("NSMenu"), "new");
        AddItem(menu, "Open", "openPage:", handler);
        AddItem(menu, "Quit", "quitApp:", handler);

        var bar = Send(GetClass("NSStatusBar"), "systemStatusBar");
        var item = Send(SendNumber(bar, "statusItemWithLength:", SquareLength), "retain");
        Send(item, "setMenu:", menu);

        var image = Send(
            Send(GetClass("NSImage"), "alloc"), "initWithContentsOfFile:", ToText(iconPath));
        SendSize(image, "setSize:", IconSize, IconSize);

        // Then macOS gives it the color that fits the menu bar.
        Send(image, "setTemplate:", 1);
        var button = Send(item, "button");
        Send(button, "setImage:", image);
        Send(button, "setToolTip:", ToText("Brollo"));
        return item;
    }

    private static void AddItem(nint menu, string title, string action, nint handler)
    {
        var item = Send(
            menu, "addItemWithTitle:action:keyEquivalent:",
            ToText(title), Selector(action), ToText(""));
        Send(item, "setTarget:", handler);
    }

    private static nint CreateHandlerClass()
    {
        var type = CreateClass(GetClass("NSObject"), "BrolloMenuHandler", 0);
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> open = &OpenPage;
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> quit = &QuitApp;
        delegate* unmanaged[Cdecl]<nint, nint, nint, byte, byte> reopen = &Reopen;
        delegate* unmanaged[Cdecl]<nint, nint, nint, nint> terminate = &Terminate;
        AddMethod(type, Selector("openPage:"), (nint)open, "v@:@");
        AddMethod(type, Selector("quitApp:"), (nint)quit, "v@:@");
        AddMethod(
            type, Selector("applicationShouldHandleReopen:hasVisibleWindows:"), (nint)reopen, "B@:@B");
        AddMethod(type, Selector("applicationShouldTerminate:"), (nint)terminate, "Q@:@");
        RegisterClass(type);
        return type;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OpenPage(nint self, nint selector, nint sender) => _open();

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void QuitApp(nint self, nint selector, nint sender) => _quit();

    // Opening an app that already runs does not start it again, but ends up here.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte Reopen(nint self, nint selector, nint app, byte hasVisibleWindows)
    {
        _open();
        return 0;
    }

    // Also when the Mac turns off. MacApp ends the process when Brollo has stopped.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint Terminate(nint self, nint selector, nint app)
    {
        _quit();
        return TerminateLater;
    }
}
