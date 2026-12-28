using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Brollo.Api.Desktop;

// Calls macOS, where a method is a message to an object or a class.
[SupportedOSPlatform("macos")]
internal static partial class ObjectiveC
{
    private const string Library = "/usr/lib/libobjc.A.dylib";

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

    [LibraryImport(Library, EntryPoint = "objc_allocateClassPair", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint CreateClass(nint parent, string name, nint extraBytes);

    [LibraryImport(Library, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static partial bool AddMethod(nint type, nint selector, nint method, string signature);

    [LibraryImport(Library, EntryPoint = "objc_registerClassPair")]
    internal static partial void RegisterClass(nint type);

    [LibraryImport(Library, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint FindClass(string name);

    [LibraryImport(Library, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RegisterSelector(string name);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint argument);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector, nint first, nint second, nint third);

    [LibraryImport(Library, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint SendText(nint target, nint selector, string text);

    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial nint SendNumber(nint target, nint selector, double number);

    // On an Apple chip, a size is passed the same way as two separate numbers.
    [LibraryImport(Library, EntryPoint = "objc_msgSend")]
    private static partial nint SendSize(nint target, nint selector, double width, double height);
}
