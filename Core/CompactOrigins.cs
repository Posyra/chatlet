using Avalonia;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Core;

/// <summary>Stable desktop coordinates for one compact presentation. Never sample an animation envelope.</summary>
internal sealed class CompactOrigins
{
    private readonly record struct Site(PixelPoint Point, Size Size, bool FromRight, bool FromBottom)
    {
        public PixelPoint At(Desktop screen, Size size, int margin)
        {
            // Keep one reference edge throughout measurement, streaming, resizing and peeking.
            // Reclassifying the corner on every reflow can flip it after crossing the midpoint.
            var x = Point.X + (FromRight ? screen.Px(Size.Width) - screen.Px(size.Width) : 0);
            var y = Point.Y + (FromBottom ? screen.Px(Size.Height) - screen.Px(size.Height) : 0);
            return screen.TravelFor(size, margin).Clamp(new PixelPoint(x, y));
        }
    }

    private Site? _capsule, _bubble;
    private Site? Get(ViewChoice mode) => mode == ViewChoice.Capsule ? _capsule : _bubble;
    public PixelPoint? For(ViewChoice mode) => Get(mode)?.Point;
    public void Reset() => _capsule = _bubble = null;

    public void Remember(Desktop desktop, ViewChoice mode, PixelPoint point, Size size, int margin, bool moved = false)
    {
        if (!moved && Get(mode) is not null) return;
        var travel = desktop.TravelFor(size, margin);
        var site = new Site(point, size, point.X > travel.Left + travel.Width / 2, point.Y > travel.Top + travel.Height / 2);
        if (mode == ViewChoice.Bubble) { _bubble = site; return; }
        _capsule = site;
        // Dragging the launcher sets a new expansion site. Moving the expanded sheet
        // is independent: it must not drag the invisible launcher along with it.
        if (moved) _bubble = null;
    }

    public PixelPoint Resolve(Desktop desktop, ViewChoice mode, Size size, int margin, PixelPoint previous, Size before)
    {
        if (Get(mode) is { } saved) return saved.At(desktop, size, margin);
        if (mode == ViewChoice.Capsule) return desktop.TravelFor(size, margin).Clamp(previous);
        // An expanded hover preview is transient. Grow from the original capsule in all cases.
        if (_capsule is { } origin) { _bubble = origin; return origin.At(desktop, size, margin); }
        return desktop.Resize(previous, before, size, margin);
    }
}
