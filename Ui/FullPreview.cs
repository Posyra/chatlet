using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using ShadUI;

namespace Posyra.Chatlet.Ui;

/// <summary>
/// A short-lived image of the host control tree, never the desktop. The native window stays at
/// its saved geometry. Rendering once avoids changing line wraps and re-running host layout on
/// every compositor tick. No file, clipboard, platform capture or conversation serialization.
/// </summary>
internal sealed class FullPreview : IDisposable
{
    // RenderTargetBitmap reports a logical Size, while the renderer addresses its
    // source rectangle in backing pixels. An Image with Stretch.Fill silently crops
    // the right and bottom at fractional DPI and at Retina backing scales.
    internal sealed class PreviewSurface(RenderTargetBitmap? bitmap) : Control
    {
        internal RenderTargetBitmap? Source { get; set; } = bitmap;

        public override void Render(DrawingContext context)
        {
            if (Source is not { } source) return;
            var pixels = source.PixelSize;
            context.DrawImage(source, new Rect(0, 0, pixels.Width, pixels.Height), new Rect(Bounds.Size));
        }
    }

    public SurfaceFrame Frame { get; }
    public PreviewSurface Visual { get; }

    private bool _disposed;
    private double? _readyAt;

    internal FullPreview(RenderTargetBitmap? pixels, PixelPoint origin, Size size)
    {
        Frame = new(origin, size, 11, 1, 0, 1);
        if (pixels is not null) _readyAt = 0;
        Visual = new PreviewSurface(pixels)
        {
            Width = size.Width, Height = size.Height,
            IsHitTestVisible = false, RenderTransformOrigin = RelativePoint.TopLeft
        }.Named("Transition.Full");
        RenderOptions.SetBitmapInterpolationMode(Visual, BitmapInterpolationMode.MediumQuality);
    }

    public static FullPreview? Plan(Window host, MotionChoice mode)
    {
        if (mode != MotionChoice.Full || !host.IsVisible || host.WindowState != WindowState.Normal) return null;
        try
        {
            host.UpdateLayout();
            var size = host.ClientSize;
            if (size.Width is < 160 or > 1800 || size.Height is < 120 or > 1500) return null;
            return new FullPreview(null, host.PointToScreen(default), size);
        }
        catch (Exception error) when (error is not OutOfMemoryException) { return null; }
    }

    public static FullPreview? Capture(Window host, MotionChoice mode)
    {
        if (Plan(host, mode) is not { } preview) return null;
        if (preview.Render(host)) { preview._readyAt = 0; return preview; }
        preview.Dispose();
        return null;
    }

    public bool Render(Window host)
    {
        if (_disposed || !host.IsVisible || Visual.Source is not null) return false;
        RenderTargetBitmap? image = null;
        try
        {
            host.UpdateLayout();
            var size = host.ClientSize;
            if (size.Width is < 160 or > 1800 || size.Height is < 120 or > 1500) return false;
            // When a managed opacity lease covers the host, render its full-size
            // template root directly. Never expose the host to take a snapshot.
            var visual = host.Opacity > 0 ? host : host.GetVisualChildren().OfType<Control>().FirstOrDefault(c =>
                Math.Abs(c.Bounds.Width - size.Width) <= 1 && Math.Abs(c.Bounds.Height - size.Height) <= 1);
            if (visual is null) return false;
            var scale = Math.Min(host.RenderScaling, Math.Sqrt(4_000_000d / (size.Width * size.Height)));
            image = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
            // A closed responsive drawer can still be fading its first scrim from
            // opaque to clear. Exclude only this closed-state scrim during drawing.
            // An open history/insight drawer keeps its own backdrop and bindings.
            using var scrim = (host.Content as Panel)?.Children.OfType<ResponsiveDrawer>().FirstOrDefault() is { IsOpened: false } drawer
                ? drawer.SetValue(Drawer.OverlayBrushProperty, Brushes.Transparent, BindingPriority.Animation) : null;
            image.Render(visual);
            Visual.Source = image;
            Visual.InvalidateVisual();
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            image?.Dispose();
            return false;
        }
    }

    // A late first frame must not replace an already enlarged bubble in one jump.
    public double Mix(double progress)
    {
        if (Visual.Source is null) return 0;
        _readyAt ??= Math.Min(.98, progress);
        return Math.Clamp((progress - _readyAt.Value) / (1 - _readyAt.Value), 0, 1);
    }

    public bool Fits(Desktop screen, SurfaceFrame compact)
    {
        var from = Frame.Position;
        var to = compact.Position;
        var width = Math.Max(from.X + screen.Px(Frame.Size.Width), to.X + screen.Px(compact.Size.Width)) - Math.Min(from.X, to.X);
        var height = Math.Max(from.Y + screen.Px(Frame.Size.Height), to.Y + screen.Px(compact.Size.Height)) - Math.Min(from.Y, to.Y);
        return screen.Work.Contains(new PixelPoint(from.X + screen.Px(Frame.Size.Width / 2), from.Y + screen.Px(Frame.Size.Height / 2))) &&
            width <= screen.Px(1880) && height <= screen.Px(1580) && (double)width * height <= 2_300_000 * screen.Scale * screen.Scale;
    }

    public void Dispose()
    {
        _disposed = true;
        var source = Visual.Source;
        Visual.Source = null;
        source?.Dispose();
    }
}
