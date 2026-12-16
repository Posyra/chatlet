using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

internal sealed class Capsule : Border, IDisposable
{
    public Control Grip { get; }
    public bool IsPeeking { get; private set; }
    public bool CanPeek => _bridge.Settings.HasHoverPeek && !_bridge.Current.Data.Metadata.IsTemporary &&
        _bridge.Current.Data.HasHistory && !_bridge.HasRequest && _bridge.Current.Data.SelectedTurns.Count > 0;
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly Signal _signal;
    private readonly TextBlock _label, _peek;
    private readonly Button _close;
    private readonly Grid _bar;
    private readonly Image _mark;
    private readonly Border _badge;
    private readonly StackPanel _body;
    private bool _unread;
    private bool _wasBusy;
    private Guid _context;

    public Capsule(ChatBridge bridge, Kit kit)
    {
        _bridge = bridge;
        _kit = kit;
        _label = kit.Text(null, 12.5, kit.Ink, FontWeight.SemiBold).Named("CapsuleLabel");
        _signal = new Signal(kit);
        _peek = kit.Text(null, 13, kit.Muted, wrap: true).Named("Peek");
        _peek.MaxLines = 3;
        _peek.TextTrimming = TextTrimming.CharacterEllipsis;
        _peek.Margin = new Thickness(6, 0, 6, 8);
        _mark = Brand.Mark(24);
        _close = kit.Button(Glyph.X, null, Of("隐藏浮语", "Hide Chatlet"), () => bridge.Run(Intent.Hide), height: 26, iconSize: 15).Named("CapsuleHide");
        _close.CornerRadius = new CornerRadius(15);
        _bar = Columns("Auto,*,Auto,Auto", 5, _mark, _label, _signal, _close);
        _bar.Height = 34;
        _bar.VerticalAlignment = VerticalAlignment.Center;
        _body = Col(2, _bar, _peek);
        _body.VerticalAlignment = VerticalAlignment.Center;
        Grip = new Border { Background = Brushes.Transparent, Child = _body, Cursor = new Cursor(StandardCursorType.Hand) }.Named("CapsuleGrip");
        _badge = new Border { Width=11, Height=11, CornerRadius=new CornerRadius(6), IsHitTestVisible=false,
            BorderBrush=kit.Paper, BorderThickness=new Thickness(2), Margin=new Thickness(0,0,6,6),
            HorizontalAlignment=HorizontalAlignment.Right, VerticalAlignment=VerticalAlignment.Bottom }.Named("CapsuleBadge");
        Child = new Panel { Children = { Grip, _badge } };
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Focusable = true;
        this.Named("Capsule");
        Refresh();
    }

    public void Refresh()
    {
        var current = _bridge.Current;
        var settings = _bridge.Settings;
        if (_context != current.Data.Metadata.Id) { _context = current.Data.Metadata.Id; _wasBusy = false; _unread = false; }
        if (current.IsBusy || !settings.HasCompletionCue) _unread = false;
        else if (_wasBusy && settings.HasCompletionCue) _unread = true;
        _wasBusy = current.IsBusy;
        if (IsPeeking && !CanPeek) { IsPeeking = false; _peek.Text = null; }
        var orb = settings.CapsuleStyle == CapsuleChoice.Orb && !IsPeeking;
        var showTitle = settings.CapsuleStyle == CapsuleChoice.Topic && !current.Data.Metadata.IsTemporary;
        var small = !IsPeeking && settings.CapsuleWidth < 158;
        var text = _bridge.HasRequest ? (small ? Of("确认", "Check") : Of("等你确认", "Review")) :
            _unread ? (small ? Of("已完成", "Ready") : Of("回复就绪", "Ready")) :
            showTitle ? _bridge.Topic : current.IsBusy ? (small ? Of("回复中", "Busy") : Of("正在回复", "Replying")) :
            current.Input.HasContent ? Of("有草稿", "Draft") : current.Data.HasHistory ? Of("继续对话", "Resume") : Of("开始对话", "New chat");
        _label.Text = orb ? null : text;
        _label.Foreground = _unread || _bridge.HasRequest ? _kit.Accent : _kit.Ink;
        _label.IsVisible = _close.IsVisible = !orb;
        _signal.IsVisible = !orb && (current.IsBusy || _unread || _bridge.HasRequest);
        _signal.Update(current.IsBusy, _bridge.HasRequest, settings.HasActivityMotion);
        _badge.IsVisible = orb && (current.IsBusy || _unread || _bridge.HasRequest);
        _badge.Background = _bridge.HasRequest ? _kit.Peach.Solid : _unread ? _kit.Solid : _kit.Sky.Solid;
        _body.VerticalAlignment = IsPeeking ? VerticalAlignment.Top : VerticalAlignment.Center;
        _bar.ColumnSpacing = orb ? 0 : 4;
        _bar.HorizontalAlignment = orb ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        _mark.Width = _mark.Height = orb ? 28 : 23;
        Padding = orb ? default : new Thickness(8, 0, 6, 0);
        _peek.IsVisible = IsPeeking;
        AutomationProperties.SetName(this, Of("继续对话", "Resume conversation") + " · " + (_unread ? Of("回复就绪", "Reply ready") : _bridge.Status));
    }

    public bool SetPeek(bool show)
    {
        if (IsPeeking == show) return false;
        if (!show)
        {
            IsPeeking = false;
            _peek.Text = null;
            Refresh(); // Restore orb padding, centered grip and title in the same pass.
            return true;
        }
        if (!CanPeek || TurnContent.Read(_bridge.Current.Data.SelectedTurns[^1]).Preview(155) is not { Length: > 0 } text) return false;
        IsPeeking = true;
        _peek.Text = text;
        Refresh();
        _kit.Motion.Enter(_peek, 3, duration: 135);
        return true;
    }

    public void Dispose()
    {
        _signal.Pause();
        _peek.Text = _label.Text = null;
    }
}
