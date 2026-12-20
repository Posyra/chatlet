using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Everywhere.Automation;
using Everywhere.Interop;
using Everywhere.ProcessIsolation.Automation;

namespace Posyra.Chatlet.Proof;

/// <summary>The stock headless helper ignores visibility. Use real Avalonia show/hide events on virtual displays.</summary>
internal sealed class VirtualWindows : IWindowHelper
{
    public Window? Bubble { get; set; }
    public void SetCloaked(Window window, bool cloaked) { if (cloaked) window.Hide(); else window.Show(); }
    public bool GetEffectiveVisible(Window window) => window.IsVisible;
    public bool BringToForeground(Window window) { window.Activate(); return true; }
    public void SetWindowProperties(Window window, WindowInputMode? inputMode = null, bool? hitTestVisible = null, WindowLayer? layer = null) { }
    public bool TryPrepareInput(Window window) => false;
    public IWindowInputCapture? TryCaptureInput(Window window) => null;
    public void RaiseWindow(Window window) { }
    public bool? IsRegionCovered(Window window, PixelRect bounds) => null;
    public bool AnyModelDialogOpened(Window window) => false;
    public void RequestUserAttention(Window window) { }
    public double SetCornerRadius(Window window, double radius) => radius;
    public void InitializeWindow(Window window) { }
    public bool TryGetRestoredBounds(Window window, out PixelPoint position, out Size clientSize, out WindowState nativeWindowState)
    {
        (position, clientSize, nativeWindowState) = (window.Position, window.ClientSize, window.WindowState);
        return nativeWindowState == WindowState.Normal && clientSize is { Width: > 0, Height: > 0 };
    }
    public bool TrySetRestoredBounds(Window window, PixelPoint normalPosition, Size normalClientSize) => false;
}

internal sealed class VirtualPicker : IScreenSelectionService
{
    public bool Cancel { get; set; }
    public bool Fail { get; set; }
    public int ScreenshotAttempts { get; private set; }
    public Task<RemoteVisualAnchor?> PickApplicationWindowAsync(IHostedVisualContext context, CancellationToken token = default) =>
        PickVisualElementAsync(context, null, token);
    public async Task<RemoteVisualAnchor?> PickVisualElementAsync(IHostedVisualContext context, ScreenSelectionMode? mode, CancellationToken token = default)
    {
        await Task.Delay(25, token);
        return Cancel ? null : await context.AcquireAnchorAsync(VisualElementLocator.Pointer, VisualElementResolution.TopLevel, cancellationToken: token);
    }
    public async Task<Bitmap?> TakeScreenshotAsync(IHostedVisualContext context, ScreenSelectionMode? mode, CancellationToken token = default)
    {
        ScreenshotAttempts++;
        if (Fail) throw new UnauthorizedAccessException();
        await Task.Delay(25, token);
        return Cancel ? null : new Bitmap("docs/images/intro.png");
    }
}
