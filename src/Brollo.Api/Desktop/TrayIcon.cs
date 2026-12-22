using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Brollo.Api.Desktop;

// The icon next to the clock of Windows, with a menu to open the page or stop the app.
[SupportedOSPlatform("windows")]
public sealed partial class TrayIcon : IDisposable
{
    private const uint IconMessage = 0x8001;
    private const uint CloseMessage = 0x10;
    private const uint DestroyMessage = 0x2;
    private const uint LeftButtonUp = 0x202;
    private const uint RightButtonUp = 0x205;
    private const uint AddIcon = 0;
    private const uint DeleteIcon = 2;
    private const uint HasMessageIconAndTip = 0x1 | 0x2 | 0x4;
    private const uint ReturnCommand = 0x100 | 0x2;
    private const int SmallIconSize = 49;
    private const int OpenCommand = 1;
    private const int QuitCommand = 2;

    private readonly Action _open;
    private readonly Action _quit;
    private readonly WindowProcedure _procedure;
    private readonly TaskCompletionSource<nint> _window = new();
    private readonly Thread _thread;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private nint _icon;

    public TrayIcon(Action open, Action quit)
    {
        _open = open;
        _quit = quit;
        _procedure = HandleMessage;

        // Windows sends the clicks to the thread that made the window.
        _thread = new Thread(Run) { IsBackground = true, Name = "Tray icon" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    public void Dispose()
    {
        PostMessage(_window.Task.GetAwaiter().GetResult(), CloseMessage, 0, 0);
        _thread.Join();
    }

    private void Run()
    {
        var module = GetModuleHandle(null);
        const string className = "Brollo tray icon";
        var windowClass = new WindowClass
        {
            Procedure = Marshal.GetFunctionPointerForDelegate(_procedure),
            Instance = module,
            ClassName = Marshal.StringToHGlobalUni(className),
        };
        RegisterClass(windowClass);
        Marshal.FreeHGlobal(windowClass.ClassName);
        var window = CreateWindowEx(0, className, "Brollo", 0, 0, 0, 0, 0, 0, 0, module, 0);
        var size = GetSystemMetrics(SmallIconSize);
        PrivateExtractIcons(Environment.ProcessPath!, 0, size, size, out _icon, out _, 1, 0);
        Show(window);
        _window.SetResult(window);
        while (GetMessage(out var message, 0, 0, 0) > 0)
        {
            DispatchMessage(message);
        }

        DestroyIcon(_icon);
        UnregisterClass(className, module);
    }

    private nint HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == IconMessage && (uint)lParam is LeftButtonUp or RightButtonUp)
        {
            ShowMenu(window);
            return 0;
        }

        // Explorer started again, and forgot all icons.
        if (message == _taskbarCreated)
        {
            Show(window);
        }
        else if (message == DestroyMessage)
        {
            var data = CreateData(window);
            ShellNotifyIcon(DeleteIcon, data);
            PostQuitMessage(0);
        }

        return DefWindowProc(window, message, wParam, lParam);
    }

    private void ShowMenu(nint window)
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, OpenCommand, "Open");
        AppendMenu(menu, 0, QuitCommand, "Quit");
        GetCursorPos(out var position);

        // Without this, the menu stays open after a click somewhere else.
        SetForegroundWindow(window);
        var command = TrackPopupMenu(menu, ReturnCommand, position.X, position.Y, 0, window, 0);
        DestroyMenu(menu);
        if (command == OpenCommand)
        {
            _open();
        }
        else if (command == QuitCommand)
        {
            _quit();
        }
    }

    private void Show(nint window) => ShellNotifyIcon(AddIcon, CreateData(window));

    private unsafe IconData CreateData(nint window)
    {
        var data = new IconData
        {
            Size = (uint)sizeof(IconData),
            Window = window,
            Id = 1,
            Flags = HasMessageIconAndTip,
            CallbackMessage = IconMessage,
            Icon = _icon,
        };
        "Brollo".CopyTo(new Span<char>(data.Tip, 128));
        return data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public Point Position;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public nint MenuName;
        public nint ClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public nint Icon;
        public fixed char Tip[128];
        public uint State;
        public uint StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShellNotifyIcon(uint action, in IconData data);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandle(string? name);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassW")]
    private static partial ushort RegisterClass(in WindowClass windowClass);

    [LibraryImport("user32.dll", EntryPoint = "UnregisterClassW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterClass(string name, nint module);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(
        uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);

    [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
    private static partial nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    private static partial int GetMessage(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial nint DispatchMessage(in Message message);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll", EntryPoint = "PrivateExtractIconsW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PrivateExtractIcons(
        string file, int index, int width, int height, out nint icon, out uint id, uint count, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(nint menu, uint flags, nint id, string text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point position);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int TrackPopupMenu(
        nint menu, uint flags, int x, int y, int reserved, nint window, nint area);
}
