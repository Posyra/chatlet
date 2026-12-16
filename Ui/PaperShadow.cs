using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Posyra.Chatlet.Ui;

/// <summary>Bounded penumbra within the 13 DIP gutter, including on fractional-DPI render targets.</summary>
internal sealed class PaperShadow : Control
{
    // A fixed set of antialiased contours avoids a framebuffer blur on every animation
    // frame. The outer contour is faint and sits entirely within our transparent window.
    private static readonly IBrush[] Day = Profile(24, 44, 65, [12, 11, 9, 8, 6, 5, 4, 3, 2, 1, 1]);
    private static readonly IBrush[] Night = Profile(4, 9, 18, [23, 19, 16, 14, 11, 9, 7, 5, 3, 2, 1]);
    private IBrush[] _shades = Day;
    private double _radius;

    private static IBrush[] Profile(byte r, byte g, byte b, byte[] values) =>
        values.Select(a => (IBrush)new ImmutableSolidColorBrush(Color.FromArgb(a, r, g, b))).ToArray();

    public PaperShadow() => ActualThemeVariantChanged += (_, _) => Style(ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark);

    public void Style(bool dark)
    {
        _shades = dark ? Night : Day;
        InvalidateVisual();
    }

    public void Round(double radius)
    {
        if (_radius == radius) return;
        _radius = radius;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        for (var i = _shades.Length - 1; i >= 0; i--)
        {
            var width = i + .65;
            var radius = _radius + width;
            var y = Math.Min(2, width * .6);
            context.DrawRectangle(_shades[i], null,
                new Rect(-width, -width + y, Bounds.Width + width*2, Bounds.Height + width*2), radius, radius);
        }
    }
}
