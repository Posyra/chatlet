// Adapted for Chatlet from Posyra/framelet under Apache-2.0.
using System.Runtime.InteropServices;
using Avalonia;

namespace Posyra.Chatlet.Platform;

/// <summary>Read a desktop point on demand without installing an input hook.</summary>
internal static class PointerLocation
{
    public static PixelPoint? Read()
    {
        try
        {
            if (OperatingSystem.IsWindows() && GetCursorPos(out var position)) return new(position.X, position.Y);
            if (OperatingSystem.IsMacOS())
            {
                var ev = CGEventCreate(0);
                if (ev == 0) return null;
                try
                {
                    var point = CGEventGetLocation(ev);
                    return new((int)Math.Floor(point.X), (int)Math.Floor(point.Y));
                }
                finally { CFRelease(ev); }
            }
            if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            {
                var display = XOpenDisplay(0);
                if (display == 0) return null;
                try
                {
                    return XQueryPointer(display, XDefaultRootWindow(display), out _, out _, out var x, out var y, out _, out _, out _) == 0
                        ? null : new PixelPoint(x, y);
                }
                finally { XCloseDisplay(display); }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException) { }
        return null;
    }

    // The host's generic overlay-dismiss event also fires on keys and wheel input. Query
    // mouse buttons only, once per event. Unknown platforms fall back to deactivation.
    internal static bool? IsPressed()
    {
        try
        {
            if (OperatingSystem.IsMacOS()) return CGEventSourceButtonState(0, 0) || CGEventSourceButtonState(0, 1) || CGEventSourceButtonState(0, 2);
            if (OperatingSystem.IsWindows()) return GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(4) < 0;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException) { }
        return null;
    }

    [DllImport("user32")] private static extern short GetAsyncKeyState(int mouseButton);
    [DllImport(Graphics)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGEventSourceButtonState(int state, uint button);
    private const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string X11 = "libX11.so.6";
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Position(int X, int Y);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct DesktopPoint(double X, double Y);
    [DllImport("user32")] private static extern bool GetCursorPos(out Position position);
    [DllImport(Graphics)] private static extern nint CGEventCreate(nint source);
    [DllImport(Graphics)] private static extern DesktopPoint CGEventGetLocation(nint ev);
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")] private static extern void CFRelease(nint obj);
    [DllImport(X11)] private static extern nint XOpenDisplay(nint name);
    [DllImport(X11)] private static extern int XCloseDisplay(nint display);
    [DllImport(X11)] private static extern nuint XDefaultRootWindow(nint display);
    [DllImport(X11)] private static extern int XQueryPointer(nint display, nuint window, out nuint root, out nuint child, out int x, out int y, out int wx, out int wy, out uint mask);
}
