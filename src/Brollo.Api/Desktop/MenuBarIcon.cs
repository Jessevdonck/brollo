using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Brollo.Api.Desktop;

// The icon in the menu bar of macOS, with a menu to open the page or stop the app.
[SupportedOSPlatform("macos")]
public sealed unsafe class MenuBarIcon : IDisposable
{
    private const double SquareLength = -2;
    private const double IconSize = 18;
    private const nint TerminateLater = 2;

    // macOS calls static methods, and there is one icon.
    private static Action _open = () => { };
    private static Action _quit = () => { };

    private readonly Task<nint> _item;

    public MenuBarIcon(string iconPath, Action open, Action quit)
    {
        _open = open;
        _quit = quit;
        _item = MacApp.OnMainThread(() => Create(iconPath));
    }

    public void Dispose()
    {
        var item = _item.GetAwaiter().GetResult();
        MacApp.OnMainThread(() => MacApp.Send(
            MacApp.Send(MacApp.GetClass("NSStatusBar"), "systemStatusBar"), "removeStatusItem:", item))
            .GetAwaiter().GetResult();
    }

    private static nint Create(string iconPath)
    {
        var handler = MacApp.Send(CreateHandlerClass(), "new");
        MacApp.Send(MacApp.Send(MacApp.GetClass("NSApplication"), "sharedApplication"), "setDelegate:", handler);

        var menu = MacApp.Send(MacApp.GetClass("NSMenu"), "new");
        AddItem(menu, "Open", "openPage:", handler);
        AddItem(menu, "Quit", "quitApp:", handler);

        var bar = MacApp.Send(MacApp.GetClass("NSStatusBar"), "systemStatusBar");
        var item = MacApp.Send(MacApp.SendNumber(bar, "statusItemWithLength:", SquareLength), "retain");
        MacApp.Send(item, "setMenu:", menu);

        var image = MacApp.Send(
            MacApp.Send(MacApp.GetClass("NSImage"), "alloc"), "initWithContentsOfFile:", MacApp.ToText(iconPath));
        MacApp.SendSize(image, "setSize:", IconSize, IconSize);

        // Then macOS gives it the color that fits the menu bar.
        MacApp.Send(image, "setTemplate:", 1);
        var button = MacApp.Send(item, "button");
        MacApp.Send(button, "setImage:", image);
        MacApp.Send(button, "setToolTip:", MacApp.ToText("Brollo"));
        return item;
    }

    private static void AddItem(nint menu, string title, string action, nint handler)
    {
        var item = MacApp.Send(
            menu, "addItemWithTitle:action:keyEquivalent:",
            MacApp.ToText(title), MacApp.Selector(action), MacApp.ToText(""));
        MacApp.Send(item, "setTarget:", handler);
    }

    private static nint CreateHandlerClass()
    {
        var type = MacApp.CreateClass(MacApp.GetClass("NSObject"), "BrolloMenuHandler", 0);
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> open = &OpenPage;
        delegate* unmanaged[Cdecl]<nint, nint, nint, void> quit = &QuitApp;
        delegate* unmanaged[Cdecl]<nint, nint, nint, byte, byte> reopen = &Reopen;
        delegate* unmanaged[Cdecl]<nint, nint, nint, nint> terminate = &Terminate;
        MacApp.AddMethod(type, MacApp.Selector("openPage:"), (nint)open, "v@:@");
        MacApp.AddMethod(type, MacApp.Selector("quitApp:"), (nint)quit, "v@:@");
        MacApp.AddMethod(
            type, MacApp.Selector("applicationShouldHandleReopen:hasVisibleWindows:"), (nint)reopen, "B@:@B");
        MacApp.AddMethod(type, MacApp.Selector("applicationShouldTerminate:"), (nint)terminate, "Q@:@");
        MacApp.RegisterClass(type);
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
