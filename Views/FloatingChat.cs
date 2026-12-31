using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Everywhere.Chat.Links;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Views;

/// <summary>The compact modes share one platform window, independent of the host’s persisted placement and pin state.</summary>
internal sealed partial class FloatingChat : Window, IDisposable
{
    public ViewChoice Mode { get; private set; } = ViewChoice.Bubble;
    public bool IsOpen => IsVisible && !_hiding;
    public bool IsComposing => _bubble?.IsComposing == true;
    public Task Completion => Task.WhenAll(_pending);
    private readonly ChatBridge _bridge;
    private readonly ChatletSettings _s;
    private readonly FloatingStage _stage;
    private readonly CompactOrigins _origins = new();
    public bool CanResume => _lastVisible is not null && _shownChat == _bridge.Current.Data.Metadata.Id;
    private readonly List<Task> _pending = [];
    private BubbleView? _bubble;
    private Capsule? _capsule;
    private Kit _kit;
    private Desktop _desktop;
    private SurfaceFrame? _lastVisible;
    private bool _hiding, _disposed, _reflow, _afterMotion, _rebuilding, _hasDeferredStyle;
    private Guid _shownChat;
    private int _presentation;
    private readonly DispatcherTimer _idle = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private IDisposable? _hover;
    private long _lastInput;

    public FloatingChat(ChatBridge bridge, TimeProvider? time = null)
    {
        _bridge = bridge;
        _s = bridge.Settings;
        _kit = Kit.For(_s);
        SetValue(ChatLinkInteraction.InteractionProperty, bridge.Host.GetValue(ChatLinkInteraction.InteractionProperty));
        Name = "ChatletWindow";
        Title = Tr.Title;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.Manual;
        _stage = new FloatingStage(this, time);
        Configure();
        InstallDropTarget();
        _idle.Tick += Idle;
        Activated += ActivatedWindow;
        Deactivated += Blur;
        Screens.Changed += DisplaysChanged;
        PointerEntered += Entered;
        PointerExited += Left;
        AddHandler(PointerPressedEvent, Pressed, RoutingStrategies.Tunnel, true);
        AddHandler(PointerMovedEvent, Moved, RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, Released, RoutingStrategies.Tunnel, true);
        AddHandler(KeyDownEvent, Keys, RoutingStrategies.Tunnel);
        PointerCaptureLost += CaptureLost;
    }

    private void Configure()
    {
        RequestedThemeVariant = _kit.Theme;
        MotionPreference.Apply(this, _s.Motion);
        Topmost = _s.IsAlwaysOnTop;
        _stage.Style(_kit, _s.HasShadow);
    }

    public void Present(ViewChoice mode, AnchorChoice? anchor, PixelPoint? pointer, bool activate, bool animate = true, bool resume = false, FullPreview? source = null)
    {
        if (_disposed) { source?.Dispose(); return; }
        ++_presentation;
        StopDelays();
        _lastInput = Environment.TickCount64;
        var opening = !IsVisible;
        var wasHiding = _hiding;
        var entered = Mode != mode || opening;
        if (!opening && Mode == ViewChoice.Bubble && mode != Mode && !_hiding) _bubble?.SaveCursor();
        _hiding = false;
        Mode = mode;
        if (entered || wasHiding) _activeForBubble = !opening && activate && Mode == ViewChoice.Bubble && IsActive;
        if (mode == ViewChoice.Capsule) StopWatching();
        _shownChat = _bridge.Current.Data.Metadata.Id;
        if (!_kit.Matches(_s)) ResetStyle();
        Configure();
        if (mode == ViewChoice.Bubble)
        {
            if (_bubble is null)
            {
                _bubble = new BubbleView(_bridge, _kit);
                _bubble.SizeRequested += QueueReflow;
                _bubble.MenuChanged += MenuChanged;
            }
            else _bubble.Refresh();
            // Let a live hover preview fade with the outgoing capsule. Clearing
            // it here would flash the small layout inside the larger rectangle.
        }
        else
        {
            _bubble?.CloseMenu();
            if (_capsule is null) _capsule = new Capsule(_bridge, _kit);
            else if (!_capsule.SetPeek(false)) _capsule.Refresh();
        }
        _stage.Bind(_bubble, _capsule);
        var previous = ((resume && opening) || wasHiding) && _lastVisible.HasValue ? _lastVisible.Value : _stage.Target;
        var saved = _s.ShouldRememberPosition ? Core.Dock.Parse(_s.SavedPosition) : null;
        var host = _bridge.Host;
        var hostPosition = host.Position;
        var hostSize = host.ClientSize;
        var forChat = Desktop.For(Screens, hostPosition, pointer);
        var rect = new PixelRect(hostPosition.X, hostPosition.Y, forChat.Px(hostSize.Width), forChat.Px(hostSize.Height));
        if (resume && (opening || wasHiding) && _lastVisible.HasValue) anchor = null;
        else if (opening && anchor is null) anchor = _s.ManualAnchor;
        if (anchor is not null) _origins.Reset();
        var location = anchor switch
        {
            AnchorChoice.Last when saved is { } dock => dock.Display,
            AnchorChoice.Chat => rect.Center,
            null => _origins.For(mode) ?? previous.Position,
            _ => pointer
        };
        _desktop = Desktop.For(Screens, location, pointer ?? rect.Center);
        if ((opening || entered) && mode == ViewChoice.Bubble && _s.IsAutoHeight && _bubble is not null)
        {
            var bounds = _desktop.Fit(new Size(_s.BubbleWidth, _s.BubbleHeight), _s.EdgeMargin);
            _bubble.Measure(new Size(Math.Max(1, bounds.Width - 2), Math.Max(1, bounds.Height - 2)));
        }
        var size = Desired(_desktop);
        var position = anchor is { } placement
            ? _desktop.Locate(size, _s.EdgeMargin, placement, pointer, _s.PointerGap, saved, rect)
            : _origins.Resolve(_desktop, mode, size, _s.EdgeMargin, previous.Position, previous.Size);
        var next = Frame(position, size);
        SurfaceFrame? initial = null;
        if (opening)
        {
            initial = _kit.Motion.Mode == MotionChoice.Full
                ? next.Inset(_desktop, mode == ViewChoice.Bubble ? .81 : .76, pointer)
                : next with { Alpha = 0 };
        }
        else if (wasHiding) initial = _stage.Painted;
        if (source is not null)
        {
            if (source.Fits(_desktop, next))
            {
                _stage.BindFull(source);
                if (!wasHiding) initial = source.Frame;
            }
            else source.Dispose();
        }
        if (opening)
        {
            var first = animate && _kit.Motion.Mode != MotionChoice.Off && _s.Duration > 0 ? initial ?? next : next;
            _stage.Prepare(_desktop, first, next);
            ShowActivated = activate && mode == ViewChoice.Bubble;
            Show();
        }
        Move(next, animate ? entered ? _s.Duration : 145 : 0, initial);
        if (mode == ViewChoice.Bubble && _stage.Moving) WatchOutside();
        if (mode == ViewChoice.Bubble && activate)
        {
            Activate();
            if (_s.ShouldFocusInput) Dispatcher.UIThread.Post(FocusComposer, DispatcherPriority.Loaded);
        }
        if (mode == ViewChoice.Bubble && (entered || _rebuilding || wasHiding))
            Dispatcher.UIThread.Post(RestoreCursor, DispatcherPriority.Loaded);
        if (mode == ViewChoice.Capsule && IsActive) _capsule?.Focus();
        SyncIdle();
    }

    private SurfaceFrame Frame(PixelPoint position, Size size)
    {
        var folded = Mode == ViewChoice.Capsule;
        var radius = folded ? _capsule?.IsPeeking == true ? 17 : size.Height * .5 : _s.CornerRadius;
        return new(position, size, radius, (folded ? _s.CapsuleOpacity : _s.BubbleOpacity) / 100d, folded ? 1 : 0);
    }

    private Size CapsuleSize(Desktop screen) => screen.Fit(_s.CapsuleStyle == CapsuleChoice.Orb ? new Size(46, 46) :
        new Size(_s.CapsuleWidth, _s.Density == DensityChoice.Compact ? 42 : 46), _s.EdgeMargin);

    private Size Desired(Desktop screen)
    {
        if (Mode == ViewChoice.Capsule)
            return _capsule?.IsPeeking == true ? screen.Fit(new Size(Math.Max(270, _s.CapsuleWidth), 111), _s.EdgeMargin) : CapsuleSize(screen);
        var fit = screen.Fit(new Size(_s.BubbleWidth, _s.BubbleHeight), _s.EdgeMargin);
        if (_bubble is null || !_s.IsAutoHeight) return fit;
        var h = _bubble.PreferredHeight(fit.Height);
        return new(fit.Width, Math.Ceiling(h));
    }

    private void Move(SurfaceFrame next, int duration, SurfaceFrame? initial = null)
    {
        if (Mode != ViewChoice.Capsule || _capsule?.IsPeeking != true)
            _origins.Remember(_desktop, Mode, next.Position, next.Size, _s.EdgeMargin);
        _stage.To(_desktop, next, _kit.Motion.Mode, duration, Arrived, initial);
    }

    private void Arrived()
    {
        if (_disposed || _hiding) return;
        _stage.BindFull(null);
        WatchOutside();
        if (Mode == ViewChoice.Bubble) ReleaseCapsule();
        else ReleaseBubble();
        _stage.Bind(_bubble, _capsule);
        if (_afterMotion) { _afterMotion = false; QueueReflow(); }
    }

    public void Refresh()
    {
        if (_disposed || !IsOpen) return;
        if (_shownChat != _bridge.Current.Data.Metadata.Id)
        {
            _shownChat = _bridge.Current.Data.Metadata.Id;
            _bridge.Bookmark.Clear();
            _capsule?.SetPeek(false);
            _bubble?.CloseMenu();
        }
        if (Mode == ViewChoice.Bubble) _bubble?.Refresh();
        else _capsule?.Refresh();
        if (_hasDeferredStyle && !IsComposing) Rebuild();
        QueueReflow();
    }

    public void Rebuild()
    {
        if (_disposed || _rebuilding) return;
        if (_hiding)
        {
            // The target may still be waiting for its first committed frame.
            // Leave the cover intact and resolve the new style on the next open.
            _stage.Finish();
            if (_hiding) { _hasDeferredStyle = true; return; }
        }
        if (IsComposing) { _hasDeferredStyle = true; return; }
        _hasDeferredStyle = false;
        _rebuilding = true;
        try
        {
            var focused = _bubble?.IsKeyboardFocusWithin == true;
            if (IsOpen && Mode == ViewChoice.Bubble) _bubble?.SaveCursor();
            ResetStyle();
            if (IsOpen) Present(Mode, null, null, focused, false);
        }
        finally { _rebuilding = false; }
    }

    private void ResetStyle()
    {
        _stage.Cancel();
        _stage.BindFull(null);
        ReleaseBubble();
        ReleaseCapsule();
        _stage.Bind(null, null);
        _kit = Kit.For(_s);
        Title = Tr.Title;
    }

    public void UpdateSettings()
    {
        if (_disposed) return;
        Topmost = _s.IsAlwaysOnTop;
        WatchOutside();
        SyncIdle();
        Refresh();
    }

    private void QueueReflow()
    {
        if (!IsOpen || _disposed || _reflow) return;
        _reflow = true;
        Dispatcher.UIThread.Post(() =>
        {
            _reflow = false;
            if (!IsOpen || _disposed || _gesture is not null) return;
            if (_stage.Moving) { _afterMotion = true; return; }
            var old = _stage.Target;
            var size = Desired(_desktop);
            var position = _origins.Resolve(_desktop, Mode, size, _s.EdgeMargin, old.Position, old.Size);
            var frame = Frame(position, size);
            if (frame != old) Move(frame, Math.Min(165, _s.Duration));
        }, DispatcherPriority.Loaded);
    }

    public void PrepareForFullChat()
    {
        _activeForBubble = false;
        if (Mode == ViewChoice.Bubble) _bubble?.SaveCursor();
        _bubble?.CloseMenu();
        StopWatching();
    }

    public bool ZoomToHost(FullPreview preview, HostTransition transition)
    {
        if (_disposed || !IsOpen || !preview.Fits(_desktop, _stage.Painted)) { preview.Dispose(); return false; }
        // A same-frame reversal may already be painted at full size. The final
        // callback can run synchronously, so schedule the read before starting it.
        if (_stage.HasPreview && _stage.Painted.Full > 0)
            preview.Dispose();
        else
        {
            _stage.BindFull(preview);
            transition.PreparePreview(preview);
        }
        Dismiss(true, destination: preview.Frame, transition: transition);
        return true;
    }

    public void Dismiss(bool animate, Action? after = null, SurfaceFrame? destination = null, HostTransition? transition = null)
    {
        if (_disposed || !IsVisible) { after?.Invoke(); return; }
        StopDelays();
        var presentation = ++_presentation;
        if (!_hiding && Mode == ViewChoice.Bubble && !destination.HasValue) _bubble?.SaveCursor();
        if (!_hiding) _lastVisible = _stage.Target;
        _hiding = true;
        StopWatching();
        _gesture = null;
        _bubble?.CloseMenu();
        _idle.Stop();
        var origin = _stage.Painted;
        var target = destination ?? (_kit.Motion.Mode == MotionChoice.Full ? origin.Inset(_desktop, .83, null) : origin with { Alpha = 0 });
        // Reserve the last fifth of the selected duration for the live window.
        // The overlap belongs to the same zoom, not a second animation afterwards.
        var dissolve = Math.Min(55, _s.Duration / 5);
        var duration = destination.HasValue ? _s.Duration - dissolve : animate ? Math.Min(155, _s.Duration / 2) : 0;
        _stage.To(_desktop, target, _kit.Motion.Mode, duration, () =>
        {
            if (!_hiding || _disposed || presentation != _presentation) return;
            if (transition is null) Finish();
            else transition.Reveal(() =>
            {
                if (!_hiding || _disposed || presentation != _presentation) return;
                var frame = _stage.Painted;
                _stage.To(_desktop, frame with { Alpha = 0 }, _kit.Motion.Mode, dissolve, Finish, retiring: true);
            });
        }, retiring: true);

        void Finish()
        {
            if (!_hiding || _disposed || presentation != _presentation) return;
            Hide();
            _stage.BindFull(null);
            ReleaseBubble();
            ReleaseCapsule();
            _stage.Bind(null, null);
            _hiding = false;
            after?.Invoke();
        }
    }

    private void RestoreCursor()
    {
        if (!_disposed && IsOpen && Mode == ViewChoice.Bubble) _bubble?.RestoreCursor();
    }

    private void FocusComposer()
    {
        if (!_disposed && IsOpen && Mode == ViewChoice.Bubble) _bubble?.FocusEditor();
    }

    private void ReleaseBubble()
    {
        if (_bubble is null) return;
        _bubble.SizeRequested -= QueueReflow;
        _bubble.MenuChanged -= MenuChanged;
        _bubble.Dispose();
        _pending.RemoveAll(t => t.IsCompleted);
        if (_bubble.Completion is { IsCompleted: false } task) _pending.Add(task);
        _bubble = null;
    }

    private void ReleaseCapsule()
    {
        _capsule?.Dispose();
        _capsule = null;
    }

    private void DisplaysChanged(object? sender, EventArgs args)
    {
        if (_disposed || !IsOpen) return;
        _gesture = null;
        var point = _stage.Target.Position;
        _desktop = Desktop.For(Screens, point);
        var size = Desired(_desktop);
        Move(Frame(_desktop.TravelFor(size, _s.EdgeMargin).Clamp(point), size), 0);
    }

    protected override void OnClosing(WindowClosingEventArgs args)
    {
        if (!_disposed && args.CloseReason is not (WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown))
        {
            args.Cancel = true;
            _bridge.Run(Intent.Hide);
        }
        base.OnClosing(args);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _imports.Cancel(); _imports.Dispose();
        StopWatching();
        Screens.Changed -= DisplaysChanged;
        StopDelays();
        _idle.Stop();
        _idle.Tick -= Idle;
        _stage.Cancel();
        _stage.BindFull(null);
        if (IsKeyboardFocusWithin) FocusManager?.Focus(null);
        _gesture = null;
        ReleaseBubble();
        ReleaseCapsule();
        _stage.Bind(null, null);
        Content = null;
        Close();
    }
}
