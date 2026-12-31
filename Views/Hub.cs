using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Everywhere.I18N;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;
using LocaleKey = Posyra.Chatlet.I18N.LocaleKey;

namespace Posyra.Chatlet.Views;

/// <summary>A compact editor for the same settings instance as Mod Details. Never reads or mirrors chat text.</summary>
internal sealed partial class Hub : Border, IMainViewNavigationTopLevelItem, IDisposable
{
    public int Index => 47;
    public Glyph Icon => Glyph.MessageCircle;
    public IDynamicLocaleKey TitleKey { get; } = new DynamicLocaleKey(LocaleKey.Chatlet_Title);
    public string RouteKey { get; }
    private readonly ChatSession _session;
    private readonly ChatletSettings _s;
    private readonly Action _settings;
    private readonly bool _sidebar;
    private readonly StackPanel _root = Col(15);
    private readonly ScrollViewer _scroll;
    private readonly Dictionary<string, Button> _buttons = [];
    private readonly List<Action> _refresh = [];
    private Kit _k;
    private ActionsMenu? _menu;
    private bool _disposed, _attached, _queued, _busy;
    private int _breakpoint;
    private bool _insights, _framelet, _chinese;
    private string _keyLabel = string.Empty;
    private bool Narrow => _breakpoint < 1;
    private bool Stacked => _breakpoint < 2;

    public Hub(string route, ChatSession session, Action openSettings, bool sidebar = false)
    {
        RouteKey = route;
        _sidebar = sidebar;
        Name = sidebar ? "ChatletSidebar" : "ChatletHub";
        _session = session;
        _s = session.Bridge.Settings;
        _settings = openSettings;
        _k = Kit.For(_s);
        _root.MaxWidth = 1220;
        _scroll = Scroll(_root);
        Child = _scroll;
        AttachedToVisualTree += Attached;
        DetachedFromVisualTree += Detached;
        SizeChanged += Resized;
        session.Changed += Queue;
    }

    private void Attached(object? sender, VisualTreeAttachmentEventArgs args)
    {
        if (_disposed) return;
        _attached = true;
        Rebuild();
        _k.Motion.Enter(_root, 5, duration: 185);
    }

    private void Detached(object? sender, VisualTreeAttachmentEventArgs args)
    {
        _attached = false;
        Clear();
    }

    private void Clear()
    {
        _menu?.Dispose();
        _menu = null;
        _refresh.Clear();
        _buttons.Clear();
        _root.Children.Clear();
    }

    private int Breakpoint(double width) => width switch { < 310 when _sidebar => -1, < 490 => 0, < 810 => 1, _ => 2 };
    private void Resized(object? sender, SizeChangedEventArgs e)
    {
        if (Breakpoint(e.NewSize.Width) != _breakpoint) Queue();
    }

    private void Queue()
    {
        if (!_attached || _queued || _disposed) return;
        _queued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _queued = false;
            if (_disposed || !_attached) return;
            if (_chinese != IsChinese || !_k.Matches(_s) || Breakpoint(Bounds.Width) != _breakpoint || _insights != _session.Bridge.HasInsights ||
                _framelet != _session.Bridge.HasFramelet || _keyLabel != KeyLabel()) Rebuild();
            else Refresh();
        }, DispatcherPriority.Background);
    }

    private void Refresh()
    {
        foreach (var update in _refresh) update();
    }

    private string KeyLabel() => string.Join('|', _s.ToggleKey, _s.FoldKey, _s.GlobalKey, _session.Keys.Status);

    public void Rebuild()
    {
        if (!_attached || _disposed || _busy) return;
        _busy = true;
        try
        {
            var focus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            var key = _buttons.FirstOrDefault(entry => ReferenceEquals(entry.Value, focus)).Key;
            var offset = _scroll.Offset;
            Clear();
            _chinese = IsChinese;
            _breakpoint = Breakpoint(Bounds.Width);
            _insights = _session.Bridge.HasInsights;
            _framelet = _session.Bridge.HasFramelet;
            _keyLabel = KeyLabel();
            _k = Kit.For(_s);
            MotionPreference.Apply(this, _s.Motion);
            _menu = new(_k);
            Background = _k.Ground;
            _root.Margin = Narrow ? new Thickness(12, 15) : new Thickness(22, 18, 22, 16);
            _root.Children.Add(Header());
            var scenes = ScenesCard();
            var other = Col(12, AppearanceCard(), PositionCard(), Connections());
            _root.Children.Add(Stacked ? Col(12, scenes, other) : Columns("1.28*,*", 14, scenes, other));
            _root.Children.Add(ShortcutsCard());
            Refresh();
            _scroll.Offset = offset;
            if (key is not null && _buttons.TryGetValue(key, out var fresh)) fresh.Focus(NavigationMethod.Tab);
        }
        finally { _busy = false; }
    }

    private Button Id(Button button, string key)
    {
        _buttons.Add(key, button);
        return button.Named(key);
    }

    private Control Header()
    {
        var summary = _sidebar ? Of("切换视图时保留当前对话和草稿。", "Switch views and keep your chat and draft.") :
            Of("选择对话在哪里打开，随时接着聊。", "Choose where a chat opens and pick up where you left off.");
        var title = Col(2, _k.Text(Title, _sidebar ? 19 : 22, weight: FontWeight.Bold),
            _k.Text(summary, 12.5, _k.Muted, wrap: true));
        var settings = Of("全部设置", "All settings");
        var options = Id(_k.Button(Glyph.AdjustmentsHorizontal, Narrow ? null : settings, settings, _settings, Tone.Key, 32), "Settings");
        var brand = Columns("Auto,*,Auto", 11, Brand.Mark(Narrow ? 36 : 43), title, options);
        var actions = new WrapPanel { ItemSpacing = 7, LineSpacing = 6 };
        void Launch(Glyph icon, string title, Intent intent, Tone tone)
        {
            var button = Id(_k.Button(icon, title, title, () =>
            {
                if (_attached && !_disposed && _session.Bridge.FullEditor?.IsComposing != true) _session.Bridge.Run(intent);
            }, tone, 34), "Launch." + intent);
            button.CornerRadius = new CornerRadius(11);
            actions.Children.Add(button);
        }
        Launch(Glyph.MessageCircle, Of("打开气泡", "Open bubble"), Intent.Expand, Tone.Solid);
        Launch(Glyph.CapsuleHorizontal, Of("胶囊", "Capsule"), Intent.Fold, Tone.Accent);
        if (!_sidebar) Launch(Glyph.ArrowsDiagonal, Of("完整聊天", "Full chat"), Intent.Full, Tone.Soft);
        if (!Narrow) Launch(Glyph.Focus2, Of("找回位置", "Recenter"), Intent.Reset, Tone.Soft);
        return Col(14, brand, actions);
    }

    private Control Heading(Glyph icon, string label, Control? trailing = null)
    {
        var text = _k.Text(label, 15, weight: FontWeight.SemiBold);
        return Columns("Auto,*,Auto", 7, _k.Icon(icon, 18, _k.Accent), text, trailing ?? new Border());
    }

    private Control ShortcutsCard()
    {
        Control Binding(string name, string raw, string? status = null)
        {
            var key = Shortcuts.Parse(raw)?.ToString() ?? Of("未设置", "Not assigned");
            var label = _k.Text(name, 12.5, _k.Ink, FontWeight.Medium);
            if (string.IsNullOrWhiteSpace(raw)) return Columns("*,Auto", 8, label, _k.Text(key, 12, _k.Muted));
            var line = Columns("*,Auto", 8, label, _k.Keycap(key));
            return string.IsNullOrEmpty(status) ? line : Col(4, line, _k.Text(status, 11.5, _k.Muted, wrap: true));
        }
        var keys = new FlowGrid { MinColumnWidth = 215, Gap = 16, MaxColumns = 3, BalanceRows = true };
        keys.Children.Add(Binding(Of("切换视图", "Switch views"), _s.ToggleKey));
        keys.Children.Add(Binding(Of("收起或展开", "Fold or expand"), _s.FoldKey));
        keys.Children.Add(Binding(Of("全局唤起", "Global key"), _s.GlobalKey, _session.Keys.Status));
        return _k.Card(keys, padding: 13);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.Changed -= Queue;
        AttachedToVisualTree -= Attached;
        DetachedFromVisualTree -= Detached;
        SizeChanged -= Resized;
        Clear();
        _scroll.Content = null;
        _scroll.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Child = null;
    }
}
