using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Core;

/// <summary>Anchor fractions describe the free travel on a display, so a fold never loses a docked corner.</summary>
internal readonly record struct Dock(PixelPoint Display, double X, double Y)
{
    public string Encode() => FormattableString.Invariant($"{Display.X},{Display.Y},{X:F6},{Y:F6}");

    public static Dock? Parse(string? value)
    {
        if (value is not { Length: > 0 and < 100 } || value.Split(',') is not [var left, var top, var a, var b] ||
            !int.TryParse(left, CultureInfo.InvariantCulture, out var x) || !int.TryParse(top, CultureInfo.InvariantCulture, out var y) ||
            !double.TryParse(a, CultureInfo.InvariantCulture, out var u) || !double.TryParse(b, CultureInfo.InvariantCulture, out var v) ||
            !(u is >= 0 and <= 1 && v is >= 0 and <= 1)) return null;
        return new(new PixelPoint(x, y), u, v);
    }
}

/// <summary>Desktop coordinates use points on macOS and physical pixels on Windows and X11.</summary>
internal readonly record struct Desktop(PixelRect Work, double Scale)
{
    public static Desktop For(Screens screens, PixelPoint? preferred, PixelPoint? fallback = null)
    {
        var screen = preferred is { } position ? screens.ScreenFromPoint(position) : null;
        screen ??= fallback is { } next ? screens.ScreenFromPoint(next) : null;
        screen ??= screens.Primary ?? screens.All.FirstOrDefault();
        var bounds = screen?.WorkingArea ?? default;
        if (bounds.Width < 1 || bounds.Height < 1) bounds = new PixelRect(0, 0, 1366, 768);
        var scale = OperatingSystem.IsMacOS() ? 1 : screen?.Scaling ?? 1;
        return new(bounds, scale is > 0 and < 16 ? scale : 1);
    }

    public int Px(double logical) => (int)Math.Round(logical * Scale);

    public Size Fit(Size size, int margin)
    {
        // Prefer keeping the composer reachable over maintaining the user's margin on tiny displays.
        var x = Math.Min(margin, Math.Max(0, (Work.Width / Scale - 310) / 2));
        var y = Math.Min(margin, Math.Max(0, (Work.Height / Scale - 235) / 2));
        return new(Math.Min(size.Width, Math.Max(1, Math.Floor(Work.Width / Scale - 2 * x))),
            Math.Min(size.Height, Math.Max(1, Math.Floor(Work.Height / Scale - 2 * y))));
    }

    public Travel TravelFor(Size size, int margin)
    {
        var availableX = Math.Max(0, Work.Width - Px(size.Width));
        var availableY = Math.Max(0, Work.Height - Px(size.Height));
        var padX = Math.Min(availableX / 2, Px(margin));
        var padY = Math.Min(availableY / 2, Px(margin));
        return new(Work.X + padX, Work.Y + padY, availableX - padX * 2, availableY - padY * 2);
    }

    public PixelPoint Locate(Size size, int margin, AnchorChoice anchor, PixelPoint? pointer, int gap, Dock? remembered, PixelRect chat)
    {
        var travel = TravelFor(size, margin);
        if (anchor == AnchorChoice.Last && remembered is { } dock) return travel.At(dock.X, dock.Y);
        if (anchor == AnchorChoice.Chat && chat.Width > 0 && chat.Height > 0)
        {
            var y = chat.Center.Y - Px(size.Height / 2);
            if (chat.Right + Px(gap) <= travel.Right) return travel.Clamp(new PixelPoint(chat.Right + Px(gap), y));
            var left = chat.X - Px(gap + size.Width);
            if (left >= travel.Left) return travel.Clamp(new PixelPoint(left, y));
            return travel.Clamp(new PixelPoint(chat.Center.X - Px(size.Width / 2), y));
        }
        if (anchor is AnchorChoice.Pointer or AnchorChoice.Last && pointer is { } near && Work.Contains(near))
        {
            var start = near.X + Px(gap);
            var top = near.Y + Px(gap);
            if (start > travel.Right && near.X > Work.Center.X) start = near.X - Px(size.Width + gap);
            if (top > travel.Bottom && near.Y > Work.Center.Y) top = near.Y - Px(size.Height + gap);
            return travel.Clamp(new PixelPoint(start, top));
        }
        return anchor switch
        {
            AnchorChoice.TopLeft => travel.At(0, 0), AnchorChoice.TopRight => travel.At(1, 0),
            AnchorChoice.BottomLeft => travel.At(0, 1), AnchorChoice.BottomRight => travel.At(1, 1),
            _ => travel.At(.5, .5)
        };
    }

    public Dock Remember(PixelPoint point, Size size, int margin)
    {
        var t = TravelFor(size, margin);
        return new(Work.Center, Fraction(point.X - t.Left, t.Width), Fraction(point.Y - t.Top, t.Height));
    }

    public PixelPoint Resize(PixelPoint point, Size before, Size after, int margin)
    {
        var old = TravelFor(before, margin);
        var next = TravelFor(after, margin);
        // Preserve the nearest corner, including an exact snap on a fractional-scale display.
        var x = point.X <= old.Left + old.Width / 2 ? point.X : next.Right - (old.Right - point.X);
        var y = point.Y <= old.Top + old.Height / 2 ? point.Y : next.Bottom - (old.Bottom - point.Y);
        return next.Clamp(new PixelPoint(x, y));
    }

    public (PixelPoint Point, bool IsDocked) Snap(PixelPoint point, Size size, int margin, int distance)
    {
        var t = TravelFor(size, margin);
        var clamped = t.Clamp(point);
        if (distance <= 0) return (clamped, false);
        var range = Px(distance);
        var x = Edge(clamped.X, t.Left, t.Right, range);
        var y = Edge(clamped.Y, t.Top, t.Bottom, range);
        return (new PixelPoint(x ?? clamped.X, y ?? clamped.Y), x.HasValue || y.HasValue);
    }

    private static int? Edge(int value, int start, int end, int range)
    {
        var nearest = value - start <= end - value ? start : end;
        return start < end && Math.Abs(value - nearest) <= range ? nearest : null;
    }

    private static double Fraction(int offset, int range) => range > 0 ? Math.Clamp((double)offset / range, 0, 1) : .5;
}

internal readonly record struct Travel(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;
    public PixelPoint At(double x, double y) => new(Left + (int)Math.Round(Width * x), Top + (int)Math.Round(Height * y));
    public PixelPoint Clamp(PixelPoint p) => new(Math.Clamp(p.X, Left, Right), Math.Clamp(p.Y, Top, Bottom));
}
