using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Everywhere.Interop;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Views;

internal sealed partial class FloatingChat
{
    private IOverlayInputWatch? _watch;
    private IDisposable? _observePopups, _windowPress;
    private readonly HashSet<Popup> _popups = [];
    private int _menuDismissal;
    private int _watchGeneration;
    private bool _watchUnavailable, _activeForBubble;

    private int _captureHolds;

    public Action BeginHistory()
    {
        var presentation = _presentation;
        var resume = _bubble?.CaptureHistoryFocus(this);
        BeginCapture();
        return () =>
        {
            EndCapture();
            if (resume is null) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed && IsOpen && _presentation == presentation && _captureHolds == 0 && !Interacting) resume();
            }, DispatcherPriority.Input);
        };
    }

    public void BeginCapture()
    {
        if (_disposed || ++_captureHolds != 1) return;
        StopDelays();
        StopWatching();
        _idle.Stop();
        _stage.Finish();
    }

    public void EndCapture()
    {
        if (_disposed || _captureHolds == 0 || --_captureHolds != 0 || !IsOpen) return;
        _lastInput = Environment.TickCount64;
        WatchOutside();
        SyncIdle();
        if (_capsule?.IsPeeking == true && !IsPointerOver && _capsule.SetPeek(false)) QueueReflow();
    }

    private bool Interacting => _captureHolds > 0 || OwnedWindows.Any(w => w is Everywhere.Views.ViewerWindow { IsVisible: true }) ||
        IsComposing || _bridge.IsPicking || _bridge.Model.AddFileCommand.IsRunning || _gesture is not null ||
        _bubble?.HasPopup == true || _popups.Count != 0 || _menuDismissal != 0;

    // Ignore only the input dispatch which dismissed an owned popup. A second
    // deliberate click outside must work immediately, even in the next frame.
    private void ClosingPopup()
    {
        var generation = ++_menuDismissal;
        Dispatcher.UIThread.Post(() =>
        {
            if (_menuDismissal == generation) _menuDismissal = 0;
        }, DispatcherPriority.Background);
    }

    private void PopupChanged(Popup popup, AvaloniaPropertyChangedEventArgs args)
    {
        if (!popup.IsOpen)
        {
            if (_popups.Remove(popup)) ClosingPopup();
            return;
        }
        if (popup.PlacementTarget is not { } target || TopLevel.GetTopLevel(target) != this) return;
        _popups.Add(popup);
    }

    private void MenuChanged()
    {
        if (_bubble?.HasPopup != true) ClosingPopup();
        WatchOutside();
    }

    private void StopWatching()
    {
        ++_watchGeneration;
        _observePopups?.Dispose(); _observePopups = null;
        _windowPress?.Dispose(); _windowPress = null;
        _watch?.Dispose(); _watch = null;
        _popups.Clear();
        _menuDismissal = 0;
    }

    private void WatchOutside()
    {
        if (_disposed || _captureHolds > 0 || !IsOpen || _s.IsPinned || Mode != ViewChoice.Bubble || !_s.FoldOnOutsideClick && _s.OnBlur == BlurChoice.Keep)
        {
            StopWatching();
            return;
        }
        _observePopups ??= Popup.IsOpenProperty.Changed.AddClassHandler<Popup>(PopupChanged);
        if (!_s.FoldOnOutsideClick)
        {
            if (_watch is not null) ++_watchGeneration;
            _watch?.Dispose(); _watch = null;
            _windowPress?.Dispose(); _windowPress = null;
            return;
        }
        // A second Avalonia window need not deactivate the first (e.g. a non-activating
        // tool panel). Ignore events within the bubble, its menus and owned dialogs.
        _windowPress ??= InputElement.PointerPressedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window != this && window.Owner != this && window.Name != "ChatletMenu") FoldOutside(true);
        }, RoutingStrategies.Tunnel, true);
        if (_watchUnavailable || _bridge.InputWatcher is not { IsSupported: true } watcher) return;
        var paper = _stage.Target;
        var bounds = new PixelRect(paper.Position, new PixelSize(_desktop.Px(paper.Size.Width), _desktop.Px(paper.Size.Height)));
        try
        {
            // A toolbar dismissal can mean typing or scrolling as well as clicking. Never read
            // the editor or hit-test Avalonia from the hook thread, and never consume the event.
            var version = _watchGeneration;
            _watch ??= watcher.Watch(bounds, () =>
            {
                // A fast click can already be up by the time a long response finishes
                // laying out. Windows may expose the down state only after its hook returns.
                var pressedAtDismissal = _bridge.PointerPressed() == true;
                Dispatcher.UIThread.Post(() =>
                {
                    if (version != _watchGeneration || _disposed || _watch is null) return;
                    var outsideClick = pressedAtDismissal || _bridge.PointerPressed() == true;
                    WatchOutside(); // The host disarms each registration after one dismissal.
                    if (outsideClick) FoldOutside(true);
                }, DispatcherPriority.Input);
            }, static _ => { });
            _watch.Update(bounds, _bubble?.MenuBounds is { } menu ? [menu] : null);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _watchUnavailable = true;
            _watch?.Dispose(); _watch = null;
        }
    }

    private void Blur(object? sender, EventArgs e)
    {
        // An old deactivation may arrive after a picker has already restored a passive
        // bubble in the same native Window. It does not belong to the new presentation.
        if (!_activeForBubble) return;
        _activeForBubble = false;
        // Deactivation is also the fallback on desktops that do not expose global input.
        var clicked = _s.FoldOnOutsideClick && (_bridge.PointerPressed() ?? true);
        if (clicked || _s.OnBlur != BlurChoice.Keep) FoldOutside(clicked);
    }

    private void FoldOutside(bool click)
    {
        if (_disposed || !IsOpen || Mode != ViewChoice.Bubble || _s.IsPinned || Interacting) return;
        if (click ? !_s.FoldOnOutsideClick : IsActive || _s.OnBlur == BlurChoice.Keep) return;
        _bridge.Run(_s.OnBlur == BlurChoice.Hide ? Intent.Hide : Intent.AutoFold);
    }
}
