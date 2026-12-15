using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Ui;

/// <summary>
/// A short-lived image of the host control tree, never the desktop. The native window stays at
/// its saved geometry. Rendering once avoids changing line wraps and re-running host layout on
/// every compositor tick. No file, clipboard, platform capture or conversation serialization.
/// </summary>
internal sealed class FullPreview : IDisposable
{
    private RenderTargetBitmap? _pixels;
    public SurfaceFrame Frame { get; }
    public Image Visual { get; }

    private FullPreview(RenderTargetBitmap pixels, PixelPoint origin, Size size)
    {
        _pixels = pixels;
        Frame = new(origin, size, 11, 1, 0, 1);
        Visual = new Image
        {
            Source = pixels, Width = size.Width - 2, Height = size.Height - 2, Stretch = Stretch.Fill,
            IsHitTestVisible = false, RenderTransformOrigin = RelativePoint.TopLeft
        }.Named("Transition.Full");
        RenderOptions.SetBitmapInterpolationMode(Visual, BitmapInterpolationMode.MediumQuality);
    }

    public static FullPreview? Capture(Window host, MotionChoice mode)
    {
        if (mode != MotionChoice.Full || !host.IsVisible || host.WindowState != WindowState.Normal) return null;
        RenderTargetBitmap? image = null;
        try
        {
            host.UpdateLayout();
            var size = host.ClientSize;
            if (size.Width is < 160 or > 1800 || size.Height is < 120 or > 1500) return null;
            var origin = host.PointToScreen(default);
            var scale = Math.Min(Math.Min(1.5, host.RenderScaling), Math.Sqrt(1_600_000d / (size.Width * size.Height)));
            image = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
            image.Render(host);
            return new FullPreview(image, origin, size);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            image?.Dispose();
            return null;
        }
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
        Visual.Source = null;
        _pixels?.Dispose();
        _pixels = null;
    }
}
