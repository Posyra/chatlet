using System.ComponentModel;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Everywhere.Chat;
using Everywhere.Configuration;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Core;

namespace Posyra.Chatlet.Services;

internal sealed partial class ChatSession
{
    private ChatNavigationSnapshot? _fileOrigin;

    private void CancelPending()
    {
        _revision++;
        _queued = _explicit = false;
        _activationUntil = 0;
        if (_tracker.Capture != CaptureKind.None) _captureSuppressed = true;
        _capturePrepared = false;
        _suspended = null;
        _filePicker = false;
        _fileOrigin = null;
        Bridge.Model.AddFileCommand.PropertyChanged -= FilePickerChanged;
        _transition.Reset();
    }

    private void Visibility(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_internal || _disposed || e.Property != Visual.IsVisibleProperty) return;
        if (_host.IsVisible)
        {
            if (_capturePrepared || _tracker.Capture != CaptureKind.None)
            {
                if (_suspended is not null) _transition.Mask();
                return;
            }
            QueueReveal(false);
        }
        else if (_queued)
        {
            // Deactivation or a newer hide takes precedence over a deferred automatic reveal.
            _revision++;
            _queued = _explicit = false;
            _transition.Reset();
        }
    }

    private void Cloaked(bool hidden)
    {
        if (_internal || _disposed) return;
        if (hidden)
        {
            CancelPending();
            _shell?.Dismiss(false);
        }
        else QueueReveal(true);
    }

    private void Activation()
    {
        if (_internal || _disposed) return;
        _activationUntil = Environment.TickCount64 + 2000;
        if (_host.IsVisible && _tracker.Capture == CaptureKind.None) QueueReveal(false);
    }

    private void TrayReveal()
    {
        // The tray's resume action and Dock activation use ShowWindowMessage instead of
        // ActivateChatSessionMessage. They share the presentation rule, never the new-chat policy.
        if (_internal || _disposed) return;
        _activationUntil = Environment.TickCount64 + 2000;
        QueueReveal(true);
    }

    private void QueueReveal(bool explicitReveal)
    {
        if (_internal || _disposed || _capturePrepared || _tracker.Capture != CaptureKind.None) return;
        _explicit |= explicitReveal;
        if (_queued) return;
        _queued = true;
        var revision = ++_revision;
        // Avalonia opens synchronously inside a host message. Allow all recipients of that
        // message to finish before choosing the active surface, including a toolbar focus request.
        var initial = _tracker.Peek(_activationUntil > Environment.TickCount64, true);
        // PinOnInput / TopmostOnInput cause the hidden native editor to uncloak the window
        // when its shared text changes. This is not a second request to open the chat.
        var mirroredPin = _returning && _shell is { IsOpen: true } && _pinAtHide == false && _host.IsWindowPinned != false &&
            Bridge.Model.Settings.ChatWindow.WindowPinMode is ChatWindowPinMode.PinOnInput or ChatWindowPinMode.TopmostOnInput;
        if (_host.IsVisible && (mirroredPin || _s.Resolve(initial, Bridge.NeedsFull) != ViewChoice.Full)) _transition.Mask();
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || revision != _revision) return;
            using var framework = AssemblyLoadContext.EnterContextualReflection(null);
            var direct = _explicit;
            _queued = _explicit = false;
            var activation = _activationUntil > Environment.TickCount64;
            _activationUntil = 0;
            try
            {
                if (_tracker.Capture != CaptureKind.None || !_host.IsVisible && !direct) return;
                if (mirroredPin && !direct && !activation && !Bridge.NeedsFull && _shell is { IsOpen: true } shell)
                {
                    HideHost();
                    if (shell.Mode == ViewChoice.Bubble) shell.Activate();
                    return;
                }
                _returning = false;
                var scene = _tracker.Peek(activation, direct);
                _tracker.Consume();
                Route(scene);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { Fallback(error); }
            finally { _transition.Reset(); }
        }, DispatcherPriority.Loaded);
    }

    private void Route(Scene scene, bool resume = false)
    {
        var view = _s.Resolve(scene, Bridge.NeedsFull);
        if (view == ViewChoice.Full)
        {
            _shell?.Dismiss(false);
            if (!_host.IsVisible) Native(false);
            return;
        }
        var anchor = _shell?.IsOpen == true ? (AnchorChoice?)null : _s.Anchor;
        Compact(view, false, anchor, resume: resume);
    }

    private void Added(Scene scene)
    {
        if (_disposed || _internal || !_s.IsAutomatic || _filePicker || _tracker.Capture != CaptureKind.None) return;
        var passive = scene == Scene.Selection && _s.ShouldPreviewSelection && !_host.IsVisible && _shell?.IsOpen != true;
        var import = scene is Scene.Image or Scene.File && _s.ShouldRouteImports && _host.IsVisible;
        if (!passive && !import) return;
        var revision = _revision;
        var current = Bridge.Current;
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || revision != _revision || current != Bridge.Current || _queued || _tracker.Capture != CaptureKind.None ||
                _tracker.Peek(false, false) != scene || Bridge.NeedsFull || !_s.IsAutomatic) return;
            var mode = _s.Resolve(scene, false);
            if (mode == ViewChoice.Full || passive && (_host.IsVisible || _shell?.IsOpen == true)) return;
            try
            {
                Compact(mode, false, _s.Anchor, activate: !passive);
                _tracker.Consume();
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (!passive) Fallback(error);
                else _logger.LogWarning("Passive selection preview unavailable ({ErrorType}).", error.GetType().Name);
            }
        }, DispatcherPriority.Loaded);
    }

    private void StartCapture(Intent action)
    {
        if (_tracker.Capture != CaptureKind.None) return;
        var command = action == Intent.Pick ? Bridge.Model.PickVisualElementCommand : Bridge.Model.TakeScreenshotCommand;
        if (!command.CanExecute(null)) return;
        _suspended = _shell is { IsOpen: true } visible ? visible.Mode : null;
        _capturePrepared = true;
        _captureSuppressed = false;
        // A capture launched inside this chat must keep its draft even when the user's host
        // preference starts a new conversation for a capture launched from a hidden window.
        _internal = true;
        try
        {
            _shell?.Dismiss(false);
            _transition.Mask();
            ShowHost();
        }
        finally { _internal = false; }
        command.Execute(null);
        if (_capturePrepared && _tracker.Capture == CaptureKind.None)
        {
            var candidate = _tracker.Peek(false, false);
            CaptureEnded(candidate is Scene.Screenshot or Scene.Element ? candidate : null);
        }
    }

    private void CaptureStarted(CaptureKind kind)
    {
        if (_disposed) return;
        _revision++;
        _activationUntil = 0;
        _queued = _explicit = false;
        _captureSuppressed = false;
        if (_capturePrepared) return;
        if (_shell is { IsOpen: true } visible)
        {
            _suspended = visible.Mode;
            visible.Dismiss(false);
        }
    }

    private void CaptureEnded(Scene? scene)
    {
        if (_disposed) return;
        var previous = _suspended;
        var suppressed = _captureSuppressed;
        _capturePrepared = _captureSuppressed = false;
        _suspended = null;
        try
        {
            if (suppressed) return;
            if (scene is { } accepted && _s.IsAutomatic) Route(accepted, previous is not null);
            else if (previous is { } mode) Compact(mode, false, null, resume: true);
            else if (scene.HasValue && !_host.IsVisible) Native(false);
        }
        catch (Exception error) when (error is not OutOfMemoryException) { Fallback(error); }
        finally { _transition.Reset(); }
    }

    private void BeginFilePicker()
    {
        var command = Bridge.Model.AddFileCommand;
        if (!command.CanExecute(null)) return;
        _filePicker = true;
        _fileOrigin = Bridge.Manager.CaptureNavigationSnapshot();
        command.PropertyChanged += FilePickerChanged;
        command.Execute(null);
        if (!command.IsRunning) FinishFilePicker();
    }

    private void FilePickerChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(IAsyncRelayCommand.IsRunning) && !Bridge.Model.AddFileCommand.IsRunning) FinishFilePicker();
    }

    private void FinishFilePicker()
    {
        if (!_filePicker || _disposed) return;
        Bridge.Model.AddFileCommand.PropertyChanged -= FilePickerChanged;
        _filePicker = false;
        var origin = _fileOrigin;
        _fileOrigin = null;
        if (origin != Bridge.Manager.CaptureNavigationSnapshot() || !_host.IsVisible || Bridge.NeedsFull) return;
        _tracker.Consume();
        Compact(ViewChoice.Bubble, false, AnchorChoice.Last, resume: true);
    }
}
