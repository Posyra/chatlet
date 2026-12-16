using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Posyra.Chatlet.Platform;

/// <summary>Keep AppKit's additional order animation out of a zoom already drawn by Chatlet.</summary>
internal static class MacPresentation
{
    private const nint NoAnimation = 2;
    private const nint Managed = 1 << 2, Transient = 1 << 3, Stationary = 1 << 4;
    private const nint Primary = 1 << 16, Auxiliary = 1 << 17, Floating = 1 << 18;

    private static nint Handle(Window window) => OperatingSystem.IsMacOS() &&
        window.TryGetPlatformHandle() is IMacOSTopLevelPlatformHandle mac ? mac.NSWindow : 0;

    public static void PrepareOverlay(Window window)
    {
        var handle = Handle(window);
        if (handle == 0) return;
        Set(handle, Selector("setAnimationBehavior:"), NoAnimation);
        // A utility overlay is not a new document in Stage Manager. Leave Space,
        // full-screen eligibility, capture sharing and the host window untouched.
        var behavior = Read(handle, Selector("collectionBehavior"));
        behavior = (behavior & ~(Managed | Stationary)) | Transient;
        if (OperatingSystem.IsMacOSVersionAtLeast(13))
            behavior = (behavior & ~(Primary | Auxiliary)) | Floating;
        Set(handle, Selector("setCollectionBehavior:"), behavior);
    }

    // Avalonia moves the native origin immediately, but applies client size in the
    // next layout pass. Publish both in a single AppKit frame on our borderless
    // sheet. The host and ordinary move-only drags always use Avalonia's own path.
    public static void SetFrame(Window window, PixelPoint position, Size size)
    {
        if (!OperatingSystem.IsMacOS() || !window.IsVisible || window.Position == position ||
            window.WindowDecorations != WindowDecorations.None || window.Screens.Primary is not { } primary) return;
        var handle = Handle(window);
        if (handle == 0) return;
        var bottom = primary.Bounds.Bottom - position.Y - size.Height;
        SetFrame(handle, Selector("setFrame:display:animate:"), new CocoaRect(position.X, bottom, size.Width, size.Height), 1, 0);
    }

    // AppKit may have accepted the new frame while CAMetalLayer still holds
    // the previous drawable size. Present this layer's pending resize in the
    // same turn so the old backing cannot be scaled into the new envelope.
    public static void DisplayResize(Window window)
    {
        if (!OperatingSystem.IsMacOS() || window.WindowDecorations != WindowDecorations.None ||
            window.TryGetPlatformHandle() is not IMacOSTopLevelPlatformHandle mac) return;
        var layer = Read(mac.NSView, Selector("layer"));
        if (layer != 0) Invoke(layer, Selector("displayIfNeeded"));
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CocoaRect(double X, double Y, double Width, double Height);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern void SetFrame(nint receiver, nint selector, CocoaRect frame, byte display, byte animate);

    // The host uses a native backdrop outside the managed visual tree. Cover the
    // entire window before orderFront, but keep its controls available to render.
    public static IDisposable? Cover(Window window)
    {
        var handle = Handle(window);
        if (handle == 0) return null;
        var behavior = Read(handle, Selector("animationBehavior"));
        var alpha = ReadAlpha(handle, Selector("alphaValue"));
        Set(handle, Selector("setAnimationBehavior:"), NoAnimation);
        SetAlpha(handle, Selector("setAlphaValue:"), 0);
        return new CoverLease(window, handle, behavior, alpha);
    }

    private sealed class CoverLease(Window window, nint handle, nint behavior, double alpha) : IDisposable
    {
        private bool _done;
        public void Dispose()
        {
            if (_done || Handle(window) != handle) return;
            _done = true;
            if (ReadAlpha(handle, Selector("alphaValue")) == 0) SetAlpha(handle, Selector("setAlphaValue:"), alpha);
            if (Read(handle, Selector("animationBehavior")) == NoAnimation) Set(handle, Selector("setAnimationBehavior:"), behavior);
        }
    }

    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern double ReadAlpha(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SetAlpha(nint receiver, nint selector, double value);
    [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern nint Selector(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void Invoke(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Read(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void Set(nint receiver, nint selector, nint value);
}
