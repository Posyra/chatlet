using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Posyra.Chatlet.Ui;

/// <summary>A small status indicator. Only a visible pending reply owns a running clock.</summary>
internal sealed class Signal : Control
{
    private readonly DispatcherTimer _pulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly Stopwatch _time = new();
    private readonly Kit _kit;
    private bool _busy, _animated, _attention;

    public Signal(Kit kit)
    {
        _kit = kit;
        Width = 20;
        Height = 14;
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        _pulse.Tick += (_, _) => InvalidateVisual();
        DetachedFromVisualTree += (_, _) => Pause();
        AttachedToVisualTree += (_, _) => Sync();
    }

    public void Update(bool busy, bool attention, bool animated)
    {
        _busy = busy;
        _attention = attention;
        _animated = animated && _kit.Motion.Mode == Services.MotionChoice.Full;
        Sync();
    }

    private void Sync()
    {
        if (_animated && _busy && IsEffectivelyVisible && TopLevel.GetTopLevel(this) is { IsVisible: true })
        {
            _time.Start();
            _pulse.Start();
        }
        else Pause();
        InvalidateVisual();
    }

    public void Pause()
    {
        _pulse.Stop();
        _time.Reset();
    }

    public override void Render(DrawingContext context)
    {
        var middle = Bounds.Height / 2;
        if (!_busy || _attention)
        {
            var ink = _attention ? _kit.Peach.Solid : _kit.Solid;
            context.DrawEllipse(_attention ? _kit.Peach.Tint : _kit.Tint, null, new Point(10, middle), 6, 6);
            context.DrawEllipse(ink, null, new Point(10, middle), 3, 3);
            return;
        }
        for (var i = 0; i < 3; i++)
        {
            var wave = _animated ? (1 + Math.Sin(_time.Elapsed.TotalSeconds * 7.5 - i * 1.25)) / 2 : 0;
            var radius = 1.85 + wave * .52;
            context.DrawEllipse(_kit.Accent, null, new Point(i * 6 + 4, middle + (_animated ? 1.3 - wave * 3 : 0)), radius, radius);
        }
    }
}
