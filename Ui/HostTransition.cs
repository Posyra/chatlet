using System.Reactive.Subjects;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Ui;

/// <summary>Temporary animation-priority bindings. Never change the original window's saved bounds, theme or pin setting.</summary>
internal sealed class HostTransition(Window host) : IDisposable
{
    private readonly FrameClock _clock = new(host, ownsSurface: false);
    private BehaviorSubject<double>? _opacity;
    private IDisposable? _lease, _zoomLease, _nativeCover, _emptyMotion;
    private CancellationTokenSource? _paint;
    private Action? _exit;
    private ScaleTransform? _scale;
    private double _baseline;
    private bool _leaving;

    public void Mask(Control? emptyState = null)
    {
        Reset();
        // Only settle the covered starter grid. Its own compact-to-wide animation can
        // otherwise outlive the zoom and swap a narrow snapshot for a wide live layout.
        if (emptyState is not null && MotionPreference.ReducedProperty is { } reduced)
            _emptyMotion = emptyState.SetValue(reduced, true, BindingPriority.Animation);
        _nativeCover = MacPresentation.Cover(host);
        if (_nativeCover is null) Start(0, false);
    }

    public void LeaveAfterPaint(Window incoming, Action hide)
    {
        Reset();
        _exit = hide;
        AfterPaint(incoming, FinishExit);
    }

    public void PreparePreview(FullPreview preview)
    {
        // The host initially arranges the history overlay over the entire editor.
        // Read its settled template only after the first committed frame, while the
        // existing bubble is already zooming towards the measured destination.
        AfterPaint(host, () => preview.Render(host));
    }

    public void Reveal(Action retire)
    {
        // The outgoing sheet still covers the exact final rectangle. Restore the
        // live window before retiring the sheet, including its platform backdrop.
        Reset();
        AfterPaint(host, retire);
    }

    private void AfterPaint(Window incoming, Action completed)
    {
        CancelPaint();
        if (!incoming.IsVisible || ElementComposition.GetElementVisual(incoming) is not { } visual)
        {
            completed();
            return;
        }
        incoming.UpdateLayout();
        incoming.InvalidateVisual();
        var current = _paint = new CancellationTokenSource();
        var batch = visual.Compositor.RequestCompositionBatchCommitAsync().Rendered;
        _ = WaitAsync();

        async Task WaitAsync()
        {
            try
            {
                // Occluded or minimized windows may stop their render loop entirely.
                await batch.WaitAsync(TimeSpan.FromMilliseconds(180), current.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (current.IsCancellationRequested) { return; }
            catch (Exception error) when (error is not OutOfMemoryException) { }
            Dispatcher.UIThread.Post(() =>
            {
                if (_paint != current) return;
                _paint = null;
                current.Dispose();
                completed();
            }, DispatcherPriority.Render);
        }
    }

    private void Start(double opacity, bool zoom)
    {
        _baseline = host.Opacity;
        _opacity = new BehaviorSubject<double>(_baseline * opacity);
        _lease = host.Bind(Visual.OpacityProperty, _opacity, BindingPriority.Animation);
        if (zoom && host.Content is Control { RenderTransform: null } body)
        {
            _scale = new ScaleTransform(1, 1);
            _zoomLease = body.SetValue(Visual.RenderTransformProperty, _scale, BindingPriority.Animation);
        }
    }

    public void Fade(bool opening, int duration, MotionChoice mode, Action? complete = null)
    {
        Reset();
        if (!host.IsVisible || mode == MotionChoice.Off || duration == 0) { complete?.Invoke(); return; }
        Start(opening ? .08 : 1, mode == MotionChoice.Full);
        _leaving = !opening;
        void Apply(double t)
        {
            var p = opening ? t : 1 - t;
            _opacity?.OnNext(_baseline * (.08 + .92 * p));
            if (_scale is not null) _scale.ScaleX = _scale.ScaleY = .76 + .24 * p;
            if (t < 1) return;
            try { complete?.Invoke(); }
            finally { Reset(); }
        }
        Apply(0);
        _clock.Start(mode == MotionChoice.Reduced ? 84 : duration, Apply);
    }

    public void FinishExit()
    {
        if (_exit is { } hide) { Reset(); hide(); }
        else if (_leaving) _clock.Complete();
    }

    private void CancelPaint()
    {
        var paint = _paint;
        _paint = null;
        paint?.Cancel();
        paint?.Dispose();
    }

    public void Reset()
    {
        _leaving = false;
        _exit = null;
        CancelPaint();
        _clock.Cancel();
        _emptyMotion?.Dispose(); _emptyMotion = null;
        _nativeCover?.Dispose(); _nativeCover = null;
        _lease?.Dispose(); _lease = null;
        _opacity?.Dispose(); _opacity = null;
        _zoomLease?.Dispose(); _zoomLease = null;
        _scale = null;
    }

    public void Dispose() => Reset();
}
