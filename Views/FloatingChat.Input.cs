using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Views;

internal sealed partial class FloatingChat
{
    private sealed record Gesture(IPointer Pointer, PixelPoint Origin, SurfaceFrame Frame, bool Resize, bool IsPill)
    {
        public bool HasMoved { get; set; }
    }
    private Gesture? _gesture;

    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        _lastInput = Environment.TickCount64;
        if (_disposed || !IsOpen || e.Source is not Visual target || IsComposing) return;
        var chain = target.GetSelfAndVisualAncestors().TakeWhile(v => v != this).ToList();
        if (chain.Any(item => item is Button or ScrollBar)) return;
        if (Mode == ViewChoice.Bubble && _s.FoldOnOutsideClick &&
            !new Rect(_stage.Layers.Bounds.Size).Contains(e.GetPosition(_stage.Layers))) { FoldOutside(true); return; }
        var isPill = Mode == ViewChoice.Capsule;
        var resize = !isPill && _bubble is not null && chain.Contains(_bubble.ResizeGrip);
        var header = _bubble is not null && (chain.Contains(_bubble.Header) || chain.Contains(_bubble.EditorGrip));
        if (!isPill && !resize && !header) return;
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsRightButtonPressed)
        {
            if (isPill) _bridge.Run(Intent.Expand);
            else _bubble?.ShowMenu();
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (e.ClickCount == 2 && header && !isPill)
        {
            switch (_s.OnDoubleTap)
            {
                case DoubleAction.Fold: _bridge.Run(Intent.Fold); break;
                case DoubleAction.Full: _bridge.Run(Intent.Full); break;
                case DoubleAction.Pin: _s.IsPinned = !_s.IsPinned; break;
            }
            return;
        }
        // A click on a folding capsule can reverse the current frame. Finish only
        // once the user crosses the drag threshold and really needs its final size.
        if (!isPill) _stage.Finish();
        StopDelays();
        if (_s.IsLocked && !isPill) return;
        if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) &&
            !resize && !isPill && !_s.IsLocked)
        {
            // Native Wayland compositors can deny absolute position changes but allow interactive moves.
            BeginMoveDrag(e);
            return;
        }
        _gesture = new Gesture(e.Pointer, this.PointToScreen(e.GetPosition(this)), _stage.Target, resize, isPill);
        e.Pointer.Capture(this);
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        _lastInput = Environment.TickCount64;
        if (_disposed || !IsOpen || _gesture is not { } drag || drag.Pointer != e.Pointer) return;
        var p = this.PointToScreen(e.GetPosition(this));
        var dx = p.X - drag.Origin.X;
        var dy = p.Y - drag.Origin.Y;
        if (!drag.HasMoved && Math.Max(Math.Abs(dx), Math.Abs(dy)) < _desktop.Px(4)) return;
        if (!drag.HasMoved && drag.IsPill && !_s.IsLocked) _stage.Finish();
        drag.HasMoved = true;
        if (_s.IsLocked) return;
        var start = drag.Frame;
        if (drag.Resize)
        {
            var w = Math.Clamp(start.Size.Width + Math.Round(dx / _desktop.Scale), 320, 880);
            var h = Math.Clamp(start.Size.Height + Math.Round(dy / _desktop.Scale), 278, 1050);
            var size = _desktop.Fit(new Size(w, h), _s.EdgeMargin);
            var position = _desktop.TravelFor(size, _s.EdgeMargin).Clamp(start.Position);
            _stage.Place(_desktop, Frame(position, size));
        }
        else
        {
            var next = new PixelPoint(start.Position.X + dx, start.Position.Y + dy);
            // Keep the drag linear across display boundaries. Fit and dock only after release.
            _stage.Place(_desktop, start with { Position = next });
        }
        e.Handled = true;
    }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        if (_gesture is not { } drag || drag.Pointer != e.Pointer) return;
        _gesture = null;
        e.Pointer.Capture(null);
        e.Handled = true;
        if (!drag.HasMoved && drag.IsPill) { _bridge.Run(Intent.Expand); return; }
        FinishMove(drag);
    }

    private void CaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_gesture is not { } drag || e.Pointer != drag.Pointer) return;
        _gesture = null;
        FinishMove(drag);
    }

    private void FinishMove(Gesture drag)
    {
        if (_disposed || !IsOpen) return;
        if (!drag.HasMoved || _s.IsLocked) { QueueReflow(); return; }
        var current = _stage.Painted;
        if (drag.Resize)
        {
            _s.IsAutoHeight = false;
            _s.BubbleWidth = (int)current.Size.Width;
            _s.BubbleHeight = (int)current.Size.Height;
        }
        var center = new PixelPoint(current.Position.X + _desktop.Px(current.Size.Width / 2), current.Position.Y + _desktop.Px(current.Size.Height / 2));
        _desktop = Desktop.For(Screens, center, current.Position);
        var size = Desired(_desktop);
        var (point, docked) = _desktop.Snap(current.Position, size, _s.EdgeMargin, _s.Edge == EdgeChoice.Free || drag.Resize ? 0 : _s.SnapDistance);
        RememberMove(point, size);
        if (docked && _s.Edge == EdgeChoice.Fold && Mode == ViewChoice.Bubble)
        {
            _stage.Place(_desktop, Frame(point, size));
            _bridge.Run(Intent.Fold);
        }
        else Move(Frame(point, size), 145);
    }

    private void RememberMove(PixelPoint point, Size size)
    {
        if (Mode == ViewChoice.Capsule && _capsule?.IsPeeking == true)
        {
            var normal = CapsuleSize(_desktop);
            point = _desktop.Resize(point, size, normal, _s.EdgeMargin);
            size = normal;
        }
        _origins.Remember(_desktop, Mode, point, size, _s.EdgeMargin, moved: true);
        if (_s.ShouldRememberPosition) _s.SavedPosition = _desktop.Remember(point, size, _s.EdgeMargin).Encode();
    }

    private void Keys(object? sender, KeyEventArgs args)
    {
        _lastInput = Environment.TickCount64;
        if (args.Handled || IsComposing || !IsOpen || _disposed) return;
        if (_bubble?.HasPopup == true)
        {
            if (args.Key == Key.Escape) { _bubble.CloseMenu(); args.Handled = true; }
            return;
        }
        var pill = Mode == ViewChoice.Capsule;
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        if (Shortcuts.Match(args, _s.ToggleKey)) _bridge.Run(Intent.Full);
        else if (Shortcuts.Match(args, _s.FoldKey)) _bridge.Run(pill ? Intent.Expand : Intent.Fold);
        else if (args.Key == Key.Escape && args.KeyModifiers == KeyModifiers.None)
        {
            if (_bubble?.CloseDetails() == true || _bubble?.CollapseTray() == true) { args.Handled = true; return; }
            _bridge.Run(pill || _s.OnEscape == EscapeChoice.Hide ? Intent.Hide : _s.OnEscape == EscapeChoice.Full ? Intent.Full : Intent.Fold);
        }
        else if (pill && args.Key is Key.Enter or Key.Space) _bridge.Run(Intent.Expand);
        else if (!pill && args.Key == Key.O && args.KeyModifiers == primary && _s.HasAttachmentMenu) _bridge.Run(Intent.File);
        else if (!pill && args.Key == Key.O && args.KeyModifiers == (primary | KeyModifiers.Shift) && _s.HasAttachmentMenu) _bridge.Run(Intent.Image);
        else if (args.Key == Key.W && args.KeyModifiers == primary) _bridge.Run(Intent.Hide);
        else if (!pill && args.Key == Key.G && args.KeyModifiers == primary) _bridge.Run(Intent.SwitchSession);
        else if (args.Key == Key.N && args.KeyModifiers == primary) _bridge.Run(Intent.New);
        else if (args.Key == Key.H && args.KeyModifiers == primary) _bridge.Run(Intent.History);
        else if (args.Key == Key.I && args.KeyModifiers == (primary | KeyModifiers.Shift) && _bridge.HasInsights)
        {
            if (pill || _bubble?.OpenDetails() != true) _bridge.Run(Intent.Insights);
        }
        else if (args.Key == Key.D && args.KeyModifiers == primary) _s.IsPinned = !_s.IsPinned;
        else if (args.Key == Key.End && args.KeyModifiers == primary) _bubble?.GoToEnd();
        else if (args.Key == Key.F10 && args.KeyModifiers == KeyModifiers.Shift) _bubble?.ShowMenu(true);
        else if (args.KeyModifiers == (primary | KeyModifiers.Alt) && !_s.IsLocked && args.Key is Key.Left or Key.Up or Key.Right or Key.Down)
        {
            _stage.Finish();
            var source = _stage.Target;
            var x = args.Key == Key.Left ? -1 : args.Key == Key.Right ? 1 : 0;
            var y = args.Key == Key.Up ? -1 : args.Key == Key.Down ? 1 : 0;
            var point = _desktop.TravelFor(source.Size, _s.EdgeMargin).Clamp(new PixelPoint(source.Position.X + _desktop.Px(x * 20),
                source.Position.Y + _desktop.Px(y * 20)));
            RememberMove(point, source.Size);
            Move(Frame(point, source.Size), 105);
        }
        else return;
        args.Handled = true;
    }

    private void StopDelays()
    {
        _hover?.Dispose(); _hover = null;
        _unpeek?.Dispose(); _unpeek = null;
    }

    private void ActivatedWindow(object? sender, EventArgs e)
    {
        _activeForBubble = IsOpen && Mode == ViewChoice.Bubble;
        _lastInput = Environment.TickCount64;
    }

    private void SyncIdle()
    {
        if (_captureHolds > 0 || _s.IdleSeconds == 0 || _s.IsPinned || !IsOpen || Mode != ViewChoice.Bubble) _idle.Stop();
        else if (!_idle.IsEnabled) _idle.Start();
    }

    private void Idle(object? sender, EventArgs args)
    {
        if (!IsOpen || _disposed || _s.IdleSeconds == 0 || Mode != ViewChoice.Bubble || _s.IsPinned) { _idle.Stop(); return; }
        if (_bridge.Current.IsBusy || _bridge.Current.Input.HasContent || Interacting || IsPointerOver || _bridge.HasRequest) { _lastInput = Environment.TickCount64; return; }
        if (Environment.TickCount64 - _lastInput >= _s.IdleSeconds * 1000L) _bridge.Run(Intent.AutoFold);
    }

    private void Entered(object? sender, PointerEventArgs args)
    {
        _unpeek?.Dispose(); _unpeek = null;
        if (_disposed || _captureHolds > 0 || !IsOpen || Mode != ViewChoice.Capsule || _capsule is not { CanPeek: true, IsPeeking: false } || _gesture is not null) return;
        _hover?.Dispose();
        _hover = DispatcherTimer.RunOnce(() =>
        {
            _hover = null;
            if (!_disposed && Mode == ViewChoice.Capsule && IsOpen && IsPointerOver && _gesture is null && _capsule?.SetPeek(true) == true) QueueReflow();
        }, TimeSpan.FromMilliseconds(_s.HoverDelay));
    }

    private void Left(object? sender, PointerEventArgs args)
    {
        _hover?.Dispose(); _hover = null;
        if (_disposed || _captureHolds > 0 || _capsule?.IsPeeking != true) return;
        _unpeek?.Dispose();
        _unpeek = DispatcherTimer.RunOnce(() =>
        {
            _unpeek = null;
            if (!_disposed && !IsPointerOver && _gesture is null && _capsule?.SetPeek(false) == true) QueueReflow();
        }, TimeSpan.FromMilliseconds(120));
    }
}
