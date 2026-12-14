using System.Reactive.Subjects;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Ui;

/// <summary>Temporary animation-priority bindings. Never change the original window's saved bounds, theme or pin setting.</summary>
internal sealed class HostTransition(Window host) : IDisposable
{
    private readonly FrameClock _clock = new(host, ownsSurface: false);
    private BehaviorSubject<double>? _opacity;
    private IDisposable? _lease, _zoomLease;
    private ScaleTransform? _scale;
    private double _baseline;
    private bool _leaving;

    public void Mask()
    {
        Reset();
        Start(0, false);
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
            if (_scale is not null) _scale.ScaleX = _scale.ScaleY = .963 + .037 * p;
            if (t < 1) return;
            try { complete?.Invoke(); }
            finally { Reset(); }
        }
        Apply(0);
        _clock.Start(mode == MotionChoice.Reduced ? 84 : duration, Apply);
    }

    public void FinishExit()
    {
        if (_leaving) _clock.Complete();
    }

    public void Reset()
    {
        _leaving = false;
        _clock.Cancel();
        _lease?.Dispose(); _lease = null;
        _opacity?.Dispose(); _opacity = null;
        _zoomLease?.Dispose(); _zoomLease = null;
        _scale = null;
    }

    public void Dispose() => Reset();
}
