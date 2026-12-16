// Adapted for Chatlet from Posyra/framelet under Apache-2.0.
using Avalonia.Controls;
using Avalonia.Threading;

namespace Posyra.Chatlet.Ui;

/// <summary>Interpolates model-backed drawing properties on the compositor clock with a bounded fallback.</summary>
internal sealed class FrameClock
{
    private readonly Control _anchor;
    private readonly bool _ownsSurface;
    private readonly DispatcherTimer _fallback = new(DispatcherPriority.Render);
    private readonly TimeProvider _time;
    private long _epoch;
    private double Elapsed => _time.GetElapsedTime(_epoch).TotalMilliseconds;
    private Action<double>? _apply;
    private int _duration;
    private int _generation;
    private double _lastFrame, _progressMs;
    public bool Moving => _apply is not null;

    public FrameClock(Control anchor, bool ownsSurface = true, TimeProvider? time = null)
    {
        _anchor = anchor;
        _time = time ?? TimeProvider.System;
        _ownsSurface = ownsSurface;
        _fallback.Interval = TimeSpan.FromMilliseconds(ownsSurface ? 36 : 15);
        // Non-activating or occluded windows can stop receiving compositor frames.
        // Do not strand a reference at an intermediate scale in that case.
        _fallback.Tick += (_, _) => { if (!_ownsSurface || Elapsed - _lastFrame >= 30) Tick(); };
    }

    public void Start(int duration, Action<double> step)
    {
        Cancel();
        if (duration <= 0 || TopLevel.GetTopLevel(_anchor) is not Window { IsVisible: true } window)
        {
            step(1);
            return;
        }
        _duration = duration;
        _apply = step;
        _lastFrame = _progressMs = 0;
        _epoch = _time.GetTimestamp();
        _fallback.Start();
        // A hidden, externally owned window may never dispatch another animation frame.
        // Its queue has no cancellation API. Use our stoppable render timer for that case.
        if (!_ownsSurface) return;
        var generation = _generation;
        window.RequestAnimationFrame(Frame);
        void Frame(TimeSpan time)
        {
            if (_generation != generation || !Moving) return;
            Tick();
            if (_generation == generation && Moving) window.RequestAnimationFrame(Frame);
        }
    }

    private void Tick()
    {
        if (_apply is not { } apply) return;
        var now = Elapsed;
        // A cold layout or an expensive input callback can occupy most of the first
        // frame. Do not skip the whole visible zoom when the compositor catches up.
        var delta = Math.Max(0, now - _lastFrame);
        if (_time == TimeProvider.System && _ownsSurface)
            delta = Math.Min(delta, _lastFrame == 0 ? 16 : 34);
        _lastFrame = now;
        _progressMs += delta;
        if (_progressMs >= _duration || now >= _duration + 200 || !_anchor.IsEffectivelyVisible) { Complete(); return; }
        var t = 1 - _progressMs / _duration;
        apply(1 - t * t * t);
    }

    public void Complete()
    {
        var apply = _apply;
        Cancel();
        apply?.Invoke(1);
    }

    public void Cancel()
    {
        _generation++;
        _apply = null;
        _fallback.Stop();
    }
}
