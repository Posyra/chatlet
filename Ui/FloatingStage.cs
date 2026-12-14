using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Ui;

/// <summary>Position is the visible paper in desktop units. The shadow is outside that rectangle.</summary>
internal readonly record struct SurfaceFrame(PixelPoint Position, Size Size, double Radius, double Alpha, double Fold)
{
    public SurfaceFrame Lerp(SurfaceFrame target, double progress)
    {
        if (progress >= 1) return target;
        if (progress <= 0) return this;
        double At(double a, double b) => a + (b - a) * progress;
        return new(new PixelPoint((int)Math.Round(At(Position.X, target.Position.X)), (int)Math.Round(At(Position.Y, target.Position.Y))),
            new Size(At(Size.Width, target.Size.Width), At(Size.Height, target.Size.Height)),
            At(Radius, target.Radius), At(Alpha, target.Alpha), At(Fold, target.Fold));
    }

    public SurfaceFrame Inset(Desktop screen, double factor, PixelPoint? origin)
    {
        var center = new PixelPoint(Position.X + screen.Px(Size.Width * .5), Position.Y + screen.Px(Size.Height * .5));
        var x = Math.Clamp((origin?.X ?? center.X) - center.X, -screen.Px(210), screen.Px(210));
        var y = Math.Clamp((origin?.Y ?? center.Y) - center.Y, -screen.Px(185), screen.Px(185));
        return this with
        {
            Position = new PixelPoint(Position.X + screen.Px(Size.Width * (1 - factor) * .5) + (int)(x * .09),
                Position.Y + screen.Px(Size.Height * (1 - factor) * .5) + (int)(y * .09)),
            Size = new Size(Size.Width * factor, Size.Height * factor), Alpha = 0
        };
    }
}

/// <summary>
/// One compositor clock and a small transparent envelope. The OS window is placed at the two
/// endpoints only. Text and the editor use their final wrap width throughout a fold or reveal.
/// A reversal starts at the painted frame and cancels the earlier completion.
/// </summary>
internal sealed class FloatingStage
{
    public Canvas Layers { get; } = new();
    public SurfaceFrame Painted { get; private set; }
    public SurfaceFrame Target { get; private set; }
    public bool Moving => _clock.Moving;
    private readonly Window _window;
    private readonly FrameClock _clock;
    private readonly Canvas _canvas = new();
    private readonly Border _paper;
    private readonly PaperShadow _shadow = new() { IsHitTestVisible = false };
    private readonly TranslateTransform _offset = new();
    private readonly Panel _sheet;
    private readonly ScaleTransform _bubbleZoom = new();
    private readonly ScaleTransform _pillZoom = new();
    private Desktop _screen;
    private PixelPoint _start;
    private Control? _bubble, _pill;
    private int _padding;

    public FloatingStage(Window window, TimeProvider? time = null)
    {
        _window = window;
        _clock = new FrameClock(window, time: time);
        _paper = new Border { BorderThickness = new Thickness(1), ClipToBounds = true, Child = Layers };
        _sheet = new Panel { RenderTransform = _offset, Children = { _shadow, _paper } };
        _canvas.Children.Add(_sheet);
        window.Content = _canvas;
    }

    public void Style(Kit kit, bool shadow)
    {
        _padding = shadow ? 13 : 0;
        _paper.Background = kit.Paper;
        _paper.BorderBrush = kit.IsDark ? Kit.Brush("#4B5059") : Kit.Brush("#D7DFE5");
        _shadow.IsVisible = shadow;
        if (shadow) _shadow.Style(kit.IsDark);
    }

    public void Bind(Control? bubble, Control? pill)
    {
        if (bubble != _bubble)
        {
            if (_bubble is not null) Layers.Children.Remove(_bubble);
            _bubble = bubble;
            if (bubble is not null)
            {
                bubble.RenderTransformOrigin = RelativePoint.TopLeft;
                bubble.RenderTransform = _bubbleZoom;
                Layers.Children.Add(bubble);
            }
        }
        if (pill != _pill)
        {
            if (_pill is not null) Layers.Children.Remove(_pill);
            _pill = pill;
            if (pill is not null) { pill.RenderTransform = _pillZoom; Layers.Children.Add(pill); }
        }
    }

    public void Fit(SurfaceFrame frame)
    {
        var content = frame.Fold == 1 ? _pill : _bubble;
        if (content is null) return;
        content.Width = Math.Max(1, frame.Size.Width - 2);
        content.Height = Math.Max(1, frame.Size.Height - 2);
    }

    public void Place(Desktop desktop, SurfaceFrame frame)
    {
        _clock.Cancel();
        _screen = desktop;
        Target = frame;
        Fit(frame);
        Envelope(frame, frame);
        Paint(frame);
    }

    public void To(Desktop desktop, SurfaceFrame frame, MotionChoice mode, int duration, Action? completed = null,
        SurfaceFrame? initial = null)
    {
        var from = initial ?? Painted;
        _clock.Cancel();
        _screen = desktop;
        Target = frame;
        Fit(frame);
        if (mode == MotionChoice.Off || duration <= 0 || !_window.IsVisible || from == frame || from.Size.Width <= 0)
        {
            Place(desktop, frame);
            completed?.Invoke();
            return;
        }
        if (mode == MotionChoice.Reduced)
        {
            from = frame with { Alpha = from.Alpha == frame.Alpha ? frame.Alpha * .75 : from.Alpha };
            duration = Math.Min(100, duration);
        }
        // A move between unrelated displays must not allocate a desktop-sized transparent surface.
        if (Math.Abs((double)from.Position.X - frame.Position.X) > desktop.Px(930) ||
            Math.Abs((double)from.Position.Y - frame.Position.Y) > desktop.Px(1100)) from = frame with { Alpha = 0 };
        Envelope(from, frame);
        Paint(from);
        _clock.Start(duration, p =>
        {
            if (p >= 1)
            {
                Envelope(frame, frame);
                Paint(frame);
                completed?.Invoke();
            }
            else Paint(from.Lerp(frame, p));
        });
    }

    private void Envelope(SurfaceFrame a, SurfaceFrame b)
    {
        var x = Math.Min(a.Position.X, b.Position.X);
        var y = Math.Min(a.Position.Y, b.Position.Y);
        var w = Math.Max((a.Position.X - x) / _screen.Scale + a.Size.Width, (b.Position.X - x) / _screen.Scale + b.Size.Width);
        var h = Math.Max((a.Position.Y - y) / _screen.Scale + a.Size.Height, (b.Position.Y - y) / _screen.Scale + b.Size.Height);
        _start = new PixelPoint(x, y);
        _window.Width = Math.Ceiling(w) + _padding * 2;
        _window.Height = Math.Ceiling(h) + _padding * 2;
        var next = new PixelPoint(x - _screen.Px(_padding), y - _screen.Px(_padding));
        if (_window.Position != next) _window.Position = next;
    }

    private void Paint(SurfaceFrame frame)
    {
        Painted = frame;
        _offset.X = _padding + (frame.Position.X - _start.X) / _screen.Scale;
        _offset.Y = _padding + (frame.Position.Y - _start.Y) / _screen.Scale;
        _sheet.Width = frame.Size.Width;
        _sheet.Height = frame.Size.Height;
        _sheet.Opacity = frame.Alpha;
        _shadow.Round(frame.Radius);
        _paper.CornerRadius = new CornerRadius(frame.Radius);
        var folded = frame.Fold;
        if (_bubble is not null)
        {
            _bubble.Opacity = Math.Clamp(1 - folded * 2.3, 0, 1);
            var width = Math.Max(1, frame.Size.Width - 2);
            var height = Math.Max(1, frame.Size.Height - 2);
            var top = 0d;
            var scale = 1 - folded * .095;
            if (folded == 0 && Target.Fold == 0 && Math.Abs(width - _bubble.Width) < .01)
            {
                // While streaming, only the viewport changes height. Keep the bottom input
                // in frame instead of clipping the composer against the previous window size.
                var floor = Math.Min(155, Math.Max(1, Target.Size.Height - 2));
                _bubble.Height = Math.Max(floor, height);
                top = Math.Min(0, height - _bubble.Height);
            }
            else if (folded == 0 && _bubble.Width > 0 && _bubble.Height > 0)
                scale = Math.Clamp(Math.Min(width / _bubble.Width, height / _bubble.Height), .90, 1);
            Canvas.SetTop(_bubble, top);
            _bubbleZoom.ScaleX = _bubbleZoom.ScaleY = scale;
            _bubble.IsHitTestVisible = Target.Fold == 0;
        }
        if (_pill is not null)
        {
            _pill.Opacity = Math.Clamp((folded - .49) * 2, 0, 1);
            _pillZoom.ScaleX = _pillZoom.ScaleY = .94 + folded * .06;
            _pill.IsHitTestVisible = Target.Fold == 1;
        }
    }

    public void Finish() => _clock.Complete();
    public void Cancel() => _clock.Cancel();
}
