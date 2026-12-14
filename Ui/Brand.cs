// Adapted for Chatlet from Posyra/framelet under Apache-2.0.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Svg.Skia;
using Avalonia.Threading;

namespace Posyra.Chatlet.Ui;

/// <summary>The settings list, launch page and floating chat use the same resolution-independent artwork.</summary>
internal static class Brand
{
    private static SvgImage? _picture;

    public static Image Mark(double size)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_picture is null)
        {
            using var stream = typeof(Brand).Assembly.GetManifestResourceStream("Posyra.Chatlet.Icon.svg")
                ?? throw new InvalidOperationException("Missing Chatlet icon resource.");
            _picture = new SvgImage { Source = SvgSource.LoadFromStream(stream) };
        }
        var image = new Image { Width = size, Height = size, Source = _picture, Stretch = Stretch.Uniform, IsHitTestVisible = false };
        AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw);
        return image;
    }

    public static void Release()
    {
        _picture?.Source?.Dispose();
        _picture = null;
    }
}
