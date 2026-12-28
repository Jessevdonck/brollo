using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Brollo.Api.Desktop;

namespace Brollo.Api.Folders;

// A browser does not tell a page where a folder is, so the app shows the window of Windows or macOS itself.
public sealed partial class FolderPicker : IFolderPicker
{
    private const string Title = "Folder with your photos and videos";
    private const uint PickFolders = 0x20;
    private const uint OnlyRealFolders = 0x40;
    private const uint FileSystemPath = 0x80058000;
    private const uint TopMost = 0x8;
    private const uint ToolWindow = 0x80;
    private const uint Popup = 0x80000000;

    private int _isOpen;

    public bool IsAvailable => OperatingSystem.IsMacOS()
        ? MacApp.IsRunning
        : OperatingSystem.IsWindows() && Environment.UserInteractive;

    public async Task<string?> Pick(string? startFolder)
    {
        if (!IsAvailable || Interlocked.Exchange(ref _isOpen, 1) == 1)
        {
            return null;
        }

        try
        {
            if (OperatingSystem.IsMacOS())
            {
                return await MacApp.PickFolder(Title, startFolder);
            }

            return OperatingSystem.IsWindows() ? await ShowOnOwnThread(startFolder) : null;
        }
        finally
        {
            _isOpen = 0;
        }
    }

    // The window only works on a thread of this kind.
    [SupportedOSPlatform("windows")]
    private static Task<string?> ShowOnOwnThread(string? startFolder)
    {
        var choice = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                choice.SetResult(Show(startFolder));
            }
            catch (Exception exception)
            {
                choice.SetException(exception);
            }
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return choice.Task;
    }

    [SupportedOSPlatform("windows")]
    private static string? Show(string? startFolder)
    {
        // The browser is in front. A window that belongs to a topmost one still opens above it.
        var owner = CreateWindowEx(TopMost | ToolWindow, "STATIC", "Brollo", Popup, 0, 0, 0, 0, 0, 0, 0, 0);
        try
        {
            SetForegroundWindow(owner);
            var dialog = (IFileOpenDialog)new FileOpenDialog();
            dialog.GetOptions(out var options);
            dialog.SetOptions(options | PickFolders | OnlyRealFolders);
            dialog.SetTitle(Title);
            if (startFolder is not null && Directory.Exists(startFolder))
            {
                SHCreateItemFromParsingName(startFolder, 0, typeof(IShellItem).GUID, out var start);
                dialog.SetFolder(start);
            }

            if (dialog.Show(owner) != 0)
            {
                return null;
            }

            dialog.GetResult(out var chosen);
            chosen.GetDisplayName(FileSystemPath, out var path);
            return path;
        }
        finally
        {
            DestroyWindow(owner);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(
        uint extendedStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        string path, nint context, in Guid type, out IShellItem item);

    [ComImport]
    [Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    private class FileOpenDialog;

    // Only the methods up to the last one that is used, in the order of Windows.
    [ComImport]
    [Guid("D57C7288-D4AD-4768-BE02-9D969532D960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(nint owner);

        void SetFileTypes(uint count, nint types);

        void SetFileTypeIndex(uint index);

        void GetFileTypeIndex(out uint index);

        void Advise(nint events, out uint cookie);

        void Unadvise(uint cookie);

        void SetOptions(uint options);

        void GetOptions(out uint options);

        void SetDefaultFolder(IShellItem folder);

        void SetFolder(IShellItem folder);

        void GetFolder(out IShellItem folder);

        void GetCurrentSelection(out IShellItem item);

        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);

        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        void GetResult(out IShellItem item);
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint context, in Guid handler, in Guid type, out nint result);

        void GetParent(out IShellItem parent);

        void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
}
