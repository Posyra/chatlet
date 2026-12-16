using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Ui;

/// <summary>Position is the visible paper in desktop units. The shadow is outside that rectangle.</summary>
internal readonly record struct SurfaceFrame(PixelPoint Position, Size Size, double Radius, double Alpha, double Fold, double Full = 0)
{
    public SurfaceFrame Lerp(SurfaceFrame target, double progress)
    {
        if (progress >= 1) return target;
        if (progress <= 0) return this;
        double At(double a, double b) => a + (b - a) * progress;
        return new(new PixelPoint((int)Math.Round(At(Position.X, target.Position.X)), (int)Math.Round(At(Position.Y, target.Position.Y))),
            new Size(At(Size.Width, target.Size.Width), At(Size.Height, target.Size.Height)),
            At(Radius, target.Radius), At(Alpha, target.Alpha), At(Fold, target.Fold), At(Full, target.Full));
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
    public bool HasPreview => _full?.Visual.Source is not null;
    private readonly Window _window;
    private readonly FrameClock _clock;
    private readonly Canvas _canvas = new();
    private readonly Border _paper;
    private readonly PaperShadow _shadow = new() { IsHitTestVisible = false };
    private readonly TranslateTransform _offset = new();
    private readonly Panel _sheet;
    private readonly ScaleTransform _bubbleZoom = new();
    private readonly ScaleTransform _pillZoom = new();
    private readonly ScaleTransform _fullZoom = new();
    private FullPreview? _full;
    private Desktop _screen;
    private PixelPoint _start;
    private Control? _bubble, _pill;
    private int _padding;

    public FloatingStage(Window window, TimeProvider? time = null)
    {
        _window = window;
        MacPresentation.PrepareOverlay(window);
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
        _paper.BorderBrush = kit.Line;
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
            if (pill is not null) { pill.RenderTransformOrigin = RelativePoint.TopLeft; pill.RenderTransform = _pillZoom; Layers.Children.Add(pill); }
        }
    }

    public void BindFull(FullPreview? full)
    {
        if (_full is not null) { Layers.Children.Remove(_full.Visual); _full.Dispose(); }
        _full = full;
        if (full is null) return;
        full.Visual.RenderTransform = _fullZoom;
        Layers.Children.Add(full.Visual);
    }

    public void Fit(SurfaceFrame frame)
    {
        if (frame.Full == 1) return;
        var content = frame.Fold == 1 ? _pill : _bubble;
        if (content is null) return;
        content.Width = Math.Max(1, frame.Size.Width - 2);
        content.Height = Math.Max(1, frame.Size.Height - 2);
    }

    public void Place(Desktop desktop, SurfaceFrame frame) => Prepare(desktop, frame, frame);

    // Prime the opening frame before Show. A native window can synchronously paint inside
    // Show, Move or Resize, before the first scheduled compositor callback is dispatched.
    public void Prepare(Desktop desktop, SurfaceFrame from, SurfaceFrame target)
    {
        _clock.Cancel();
        _screen = desktop;
        Target = target;
        Fit(target);
        Envelope(from, target);
    }

    public void To(Desktop desktop, SurfaceFrame frame, MotionChoice mode, int duration, Action? completed = null,
        SurfaceFrame? initial = null, bool retiring = false)
    {
        var from = initial ?? Painted;
        _clock.Cancel();
        _screen = desktop;
        Target = frame;
        // Closing zooms the existing content. Fitting to the smaller exit rectangle
        // would reflow the last line of text and move the editor before the zoom starts.
        if (!retiring) Fit(frame);
        if (mode == MotionChoice.Off || duration <= 0 || !_window.IsVisible || from == frame || from.Size.Width <= 0)
        {
            if (retiring) Paint(frame);
            else Place(desktop, frame);
            completed?.Invoke();
            return;
        }
        if (mode == MotionChoice.Reduced)
        {
            from = frame with { Alpha = from.Alpha == frame.Alpha ? frame.Alpha * .75 : from.Alpha };
            duration = Math.Min(100, duration);
        }
        // A move between unrelated displays must not allocate a desktop-sized transparent surface.
        if (_full is null && (Math.Abs((double)from.Position.X - frame.Position.X) > desktop.Px(930) ||
            Math.Abs((double)from.Position.Y - frame.Position.Y) > desktop.Px(1100))) from = frame with { Alpha = 0 };
        // A shrinking exit or a reversal stays in the existing native rectangle.
        // Changing that rectangle can present an old buffer at its new top-left.
        if (retiring && frame.Alpha == 0 || Contains(from) && Contains(frame)) Paint(from);
        else Envelope(from, frame);
        _clock.Start(duration, p =>
        {
            if (p >= 1)
            {
                if (retiring) Paint(frame);
                else Envelope(frame, frame);
                completed?.Invoke();
            }
            else Paint(from.Lerp(frame, p));
        });
    }

    private bool Contains(SurfaceFrame frame)
    {
        if (frame.Position.X < _start.X || frame.Position.Y < _start.Y ||
            _window.Position != new PixelPoint(_start.X - _screen.Px(_padding), _start.Y - _screen.Px(_padding))) return false;
        return frame.Position.X - _start.X + _screen.Px(frame.Size.Width) <= _screen.Px(_window.Width - _padding * 2) &&
               frame.Position.Y - _start.Y + _screen.Px(frame.Size.Height) <= _screen.Px(_window.Height - _padding * 2);
    }

    private void Envelope(SurfaceFrame a, SurfaceFrame b)
    {
        var x = Math.Min(a.Position.X, b.Position.X);
        var y = Math.Min(a.Position.Y, b.Position.Y);
        var w = Math.Max((a.Position.X - x) / _screen.Scale + a.Size.Width, (b.Position.X - x) / _screen.Scale + b.Size.Width);
        var h = Math.Max((a.Position.Y - y) / _screen.Scale + a.Size.Height, (b.Position.Y - y) / _screen.Scale + b.Size.Height);
        var size = new Size(Math.Ceiling(w) + _padding * 2, Math.Ceiling(h) + _padding * 2);
        var next = new PixelPoint(x - _screen.Px(_padding), y - _screen.Px(_padding));
        // Publish the compensating transform before any move notification can expose a
        // cached pill at the new window origin. Resize and move only at the endpoints.
        _start = new PixelPoint(x, y);
        Paint(a);
        var resize = _window.Width != size.Width || _window.Height != size.Height;
        if (resize)
        {
            _window.Width = size.Width;
            _window.Height = size.Height;
            MacPresentation.SetFrame(_window, next, size);
        }
        if (_window.Position != next) _window.Position = next;
        // Position is native and immediate; Width/Height normally wait until the
        // next arrange. Flush the same layout turn before activating or yielding.
        if (resize && _window.IsVisible)
        {
            _window.UpdateLayout();
            MacPresentation.DisplayResize(_window);
        }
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
        if (_paper.CornerRadius.TopLeft != frame.Radius) _paper.CornerRadius = new CornerRadius(frame.Radius);
        var width = Math.Max(1, frame.Size.Width - 2);
        var height = Math.Max(1, frame.Size.Height - 2);
        var folded = frame.Fold;
        var full = _full?.Mix(frame.Full) ?? frame.Full;
        // Fit each already-laid-out surface into the same changing paper. This is an actual
        // uniform zoom, with a short overlapping dissolve instead of clipping text in place.
        void Zoom(Control view, ScaleTransform transform, double min, double max)
        {
            if (!(view.Width > 0 && view.Height > 0)) return;
            var factor = Math.Clamp(Math.Min(width / view.Width, height / view.Height), min, max);
            transform.ScaleX = transform.ScaleY = factor;
            Canvas.SetLeft(view, (width - view.Width * factor) * .5);
            Canvas.SetTop(view, (height - view.Height * factor) * .5);
        }
        static double Blend(double x)
        {
            var t = Math.Clamp((x - .22) / .56, 0, 1);
            return t * t * (3 - 2 * t);
        }
        if (_bubble is not null)
        {
            _bubble.Opacity = 1 - Blend(Math.Min(1, folded + full));
            if (folded == 0 && frame.Full == 0 && Target.Fold == 0 && Target.Full == 0 && Math.Abs(width - _bubble.Width) < .01)
            {
                // During streaming the composer follows the growing viewport without rewrapping.
                var floor = Math.Min(155, Math.Max(1, Target.Size.Height - 2));
                _bubble.Height = Math.Max(floor, height);
                Canvas.SetLeft(_bubble, 0);
                Canvas.SetTop(_bubble, Math.Min(0, height - _bubble.Height));
                _bubbleZoom.ScaleX = _bubbleZoom.ScaleY = 1;
            }
            else Zoom(_bubble, _bubbleZoom, .18, 1.6);
            _bubble.IsHitTestVisible = Target.Alpha > 0 && Target.Fold == 0 && Target.Full == 0;
        }
        if (_pill is not null)
        {
            _pill.Opacity = Blend(folded);
            Zoom(_pill, _pillZoom, .5, 1.65);
            _pill.IsHitTestVisible = Target.Alpha > 0 && Target.Fold == 1;
        }
        if (_full is not null)
        {
            _full.Visual.Opacity = Blend(full);
            // Border content starts one DIP inside the paper. Align the captured
            // client instead of scaling it down by the border on the final frame.
            var visual = _full.Visual;
            var factor = Math.Clamp(Math.Min(frame.Size.Width / visual.Width, frame.Size.Height / visual.Height), .08, 1.25);
            _fullZoom.ScaleX = _fullZoom.ScaleY = factor;
            Canvas.SetLeft(visual, (width - visual.Width * factor) * .5);
            Canvas.SetTop(visual, (height - visual.Height * factor) * .5);
        }
    }

    public void Finish() => _clock.Complete();
    public void Cancel() => _clock.Cancel();
}
