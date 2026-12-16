using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Posyra.Chatlet.Platform;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Ui;

/// <summary>A single themed frame, with its own keyboard scope and no nested flyout chrome.</summary>
internal sealed class ActionsMenu(Kit kit) : IDisposable
{
    public bool IsOpen => _popup is not null;
    public event Action? StateChanged;
    public PixelRect? MenuBounds { get; private set; }
    private Window? _popup;
    private Control? _anchor;
    private ScrollViewer? _scroll;
    private Window? _parent;
    private readonly List<IDisposable> _cleanup = [];

    public void Show(Control anchor, Action<RowsBuilder> populate, bool above = false, int width = 254, bool alignLeft = false, bool keyboard = false)
    {
        if (IsOpen && _anchor == anchor) { Hide(); return; }
        Hide();
        if (TopLevel.GetTopLevel(anchor) is not Window { IsVisible: true } parent) return;
        _anchor = anchor;
        _parent = parent;
        var rows = new RowsBuilder(kit, Hide, _cleanup);
        populate(rows);
        var point = anchor.PointToScreen(default);
        var desktop = Core.Desktop.For(parent.Screens, point, parent.Position);
        var below = (desktop.Work.Bottom - point.Y) / desktop.Scale - anchor.Bounds.Height;
        var over = (point.Y - desktop.Work.Y) / desktop.Scale;
        var maximum = Math.Clamp(Math.Max(below, over) - 34, 136, 474);
        width = Math.Clamp(width, 192, Math.Max(192, (int)(desktop.Work.Width / desktop.Scale) - 40));
        _scroll = Scroll(rows.Content);
        _scroll.MaxHeight = maximum;
        _scroll.Focusable = false;
        var surface = kit.Card(_scroll, radius: 16, padding: 6, background: kit.Paper);
        surface.Width = width;
        var shadow = new PaperShadow { IsHitTestVisible = false };
        shadow.Style(kit.IsDark);
        shadow.Round(16);
        var body = new Panel { Children = { shadow, surface } };
        var canvas = new Border { Padding = new Thickness(13), Child = body, Focusable = true, FocusAdorner = null, Opacity = 0 }.Named("Menu.Frame");
        // An overlay popup may be clipped to its parent’s 48-DIP one-line viewport. A
        // transient owned window also works on backends without native popup providers.
        var popup = new Window
        {
            Name = "ChatletMenu", Content = canvas, ShowInTaskbar = false, WindowDecorations = WindowDecorations.None,
            CanResize = false, WindowStartupLocation = WindowStartupLocation.Manual, SizeToContent = SizeToContent.Manual,
            Background = Brushes.Transparent, Topmost = parent.Topmost, RequestedThemeVariant = kit.Theme,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent], Width = width + 26
        };
        MacPresentation.PrepareOverlay(popup);
        _popup = popup;
        // Measure the rows directly. A detached ScrollViewer has no template or extent yet.
        rows.Content.Measure(new Size(width - 14, double.PositiveInfinity));
        var up = above;
        void Locate(double extent)
        {
            var height = Math.Ceiling(Math.Min(maximum, extent + 1)) + 40;
            popup.Height = height;
            up = above ? over >= height - 9 || over > below : below < height - 9 && over > below;
            var x = point.X + desktop.Px(alignLeft ? -13 : anchor.Bounds.Width - width - 13);
            var y = point.Y + desktop.Px(up ? 9 - height : anchor.Bounds.Height - 9);
            popup.Position = desktop.TravelFor(new Size(width + 26, height), 1).Clamp(new PixelPoint(x, y));
            MenuBounds = new PixelRect(popup.Position, new PixelSize(desktop.Px(width + 26), desktop.Px(height)));
        }
        Locate(rows.Content.DesiredSize.Height);
        KeyboardNavigation.SetTabNavigation(canvas, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetIsTabStop(canvas, false);
        canvas.AddHandler(InputElement.KeyDownEvent, KeyDown, RoutingStrategies.Tunnel);
        popup.Closed += Closed;
        popup.Deactivated += Deactivated;
        parent.AddHandler(InputElement.PointerPressedEvent, OwnerPressed, RoutingStrategies.Tunnel, true);
        parent.Closed += ParentClosed;
        anchor.DetachedFromVisualTree += Detached;
        try
        {
            // Native Show can paint before an owned popup has measured its scroll
            // extent. Never expose its provisional height or a full-opacity first frame.
            kit.Motion.Enter(body, up ? 4 : -4, scale: .972, duration: 155);
            popup.Show(parent);
            popup.UpdateLayout();
            if (_scroll is { Extent.Height: > 0 } viewport) Locate(viewport.Extent.Height);
            canvas.Opacity = 1;
        }
        catch { Hide(); throw; }
        StateChanged?.Invoke();
        Dispatcher.UIThread.Post(() =>
        {
            if (_popup != popup) return;
            if (keyboard) FocusAt(0);
            else canvas.Focus(NavigationMethod.Unspecified);
        }, DispatcherPriority.Loaded);
    }

    private void Deactivated(object? sender, EventArgs args)
    {
        if (sender != _popup) return;
        Dispatcher.UIThread.Post(() => { if (sender == _popup && !_popup!.IsActive) Hide(); }, DispatcherPriority.Input);
    }
    private void Detached(object? sender, VisualTreeAttachmentEventArgs args) => Hide();
    private void ParentClosed(object? sender, EventArgs args) => Hide();
    private void OwnerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual target && target.GetSelfAndVisualAncestors().Contains(_anchor)) return;
        Hide();
    }

    private void KeyDown(object? sender, KeyEventArgs args)
    {
        if (!IsOpen || args.Handled || args.KeyModifiers != KeyModifiers.None) return;
        if (args.Key == Key.Escape)
        {
            var target = _anchor;
            Hide();
            if (target?.IsEffectivelyVisible == true) target.Focus();
        }
        else if (args.Key is Key.Up or Key.Down or Key.Home or Key.End)
        {
            var targets = Targets();
            if (targets.Length == 0) return;
            var active = Array.FindIndex(targets, button => button.IsKeyboardFocusWithin ||
                button.Parent is Grid group && group.Children.Count == 2 && group.Children[1] is Button arrow &&
                arrow.Classes.Contains("QuickSend") && arrow.IsKeyboardFocusWithin);
            var index = args.Key switch
            {
                Key.End => targets.Length - 1, Key.Home => 0,
                Key.Up => active <= 0 ? targets.Length - 1 : active - 1,
                _ => (active + 1) % targets.Length
            };
            FocusAt(index);
        }
        else return;
        args.Handled = true;
    }

    private Button[] Targets() => _scroll is null ? [] : [.. _scroll.GetVisualDescendants().OfType<Button>()
        .Where(b => b.Focusable && b.IsEffectivelyEnabled && b.IsEffectivelyVisible && b.Tag is Tone && !b.Classes.Contains("QuickSend"))];
    private void FocusAt(int index)
    {
        if (Targets().ElementAtOrDefault(index) is not { } button) return;
        button.Focus(NavigationMethod.Directional);
        button.BringIntoView();
    }

    private void Closed(object? sender, EventArgs args) { if (sender == _popup) Release(false); }

    public void Hide() => Release(true);

    private void Release(bool close)
    {
        if (_popup is not { } popup) return;
        _popup = null;
        popup.Closed -= Closed;
        popup.Deactivated -= Deactivated;
        if (popup.Content is Control body) body.RemoveHandler(InputElement.KeyDownEvent, KeyDown);
        if (_parent is { } parent)
        {
            parent.RemoveHandler(InputElement.PointerPressedEvent, OwnerPressed);
            parent.Closed -= ParentClosed;
        }
        if (_anchor is { } anchor) anchor.DetachedFromVisualTree -= Detached;
        _parent = null;
        _anchor = null;
        MenuBounds = null;
        if (close) popup.Close();
        popup.Content = null;
        StateChanged?.Invoke();
        if (_scroll is { } scroll)
        {
            scroll.Content = null;
            scroll.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
            if (scroll.Parent is Border owner) owner.Child = null;
            _scroll = null;
        }
        foreach (var binding in _cleanup) binding.Dispose();
        _cleanup.Clear();
    }

    public void Dispose() => Hide();

    internal sealed class RowsBuilder(Kit kit, Action close, List<IDisposable> cleanup)
    {
        public StackPanel Content { get; } = Col(1);
        public void Own(IDisposable lifetime) => cleanup.Add(lifetime);
        public void Break() => Content.Children.Add(kit.Divider().Margin(7, 4));
        public void Caption(string caption) => Content.Children.Add(kit.Text(caption, 11.5, kit.Muted, FontWeight.SemiBold).Margin(9, 4));
        public void Add(Glyph icon, string title, Action action, string id, string? hint = null, bool selected = false)
        {
            var label = kit.Text(title, 13, selected ? kit.Accent : kit.Ink, selected ? FontWeight.SemiBold : FontWeight.Normal);
            var text = kit.Text(hint, 11.5, kit.Muted);
            text.MaxWidth = 96;
            var key = hint is "Esc" || hint?.StartsWith('⌘') == true || hint?.StartsWith("Ctrl+", StringComparison.Ordinal) == true;
            Control tail = key ? kit.Keycap(hint!) : text;
            var content = Columns("19,*,Auto", 8, kit.Icon(icon, 16, selected ? kit.Accent : kit.Muted), label,
                selected ? kit.Icon(Glyph.Check, 15, kit.Accent) : tail);
            var item = Build(content, title, action, id, selected, 32);
            if (!string.IsNullOrWhiteSpace(hint))
            {
                Avalonia.Automation.AutomationProperties.SetHelpText(item, hint);
                if (!key) HintTip.Set(item, title + " · " + hint);
            }
            Content.Children.Add(item);
        }
        public Button Detail(Control icon, string title, string? description, Action action, string id, Swatch shade,
            bool selected = false, (string Label, Action Trigger)? send = null)
        {
            var glyph = new Border { Width = 29, Height = 29, CornerRadius = new CornerRadius(10),
                Background = shade.Tint, VerticalAlignment = VerticalAlignment.Center, Child = icon };
            var heading = kit.Text(title, 13, kit.Ink, FontWeight.SemiBold);
            var sub = kit.Text(description, 11.5, kit.Muted);
            sub.IsVisible = !string.IsNullOrWhiteSpace(description);
            var marker = kit.Icon(Glyph.Check, 15, kit.Accent);
            marker.IsVisible = selected;
            var row = Columns("Auto,*,Auto", 9, glyph, Col(1, heading, sub), marker);
            var option = Build(row, title, action, id, selected, 48);
            if (send is { } quick)
            {
                var arrow = kit.Button(Glyph.ArrowUp, null, quick.Label, () => { close(); quick.Trigger(); }, Tone.Accent, 31, 16)
                    .Named("Menu.Send" + id);
                arrow.VerticalAlignment = VerticalAlignment.Center;
                arrow.CornerRadius = new CornerRadius(16);
                arrow.Margin = new Thickness(0, 0, 5, 0);
                // The arrow is an explicit secondary action. Up/down move between actions,
                // right/left select a side, and Tab still traverses both controls.
                arrow.Classes.Add("QuickSend");
                option.KeyDown += (_, e) => { if (e.Key == Key.Right && e.KeyModifiers == KeyModifiers.None) e.Handled = arrow.Focus(NavigationMethod.Directional); };
                arrow.KeyDown += (_, e) => { if (e.Key == Key.Left && e.KeyModifiers == KeyModifiers.None) e.Handled = option.Focus(NavigationMethod.Directional); };
                Content.Children.Add(Columns("*,Auto", 3, option, arrow));
            }
            else Content.Children.Add(option);
            return option;
        }
        public void Toggles(params (Glyph Icon, string Text, string Id, bool Active, Action Change)[] items)
        {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(',', items.Select(_ => "*"))), ColumnSpacing = 5 };
            foreach (var (item, index) in items.Select((value, index) => (value, index)))
            {
                var color = item.Active ? kit.Accent : kit.Muted;
                var label = kit.Text(item.Text, 11.5, color, FontWeight.Medium);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                var button = kit.Surface(Col(3, kit.Icon(item.Icon, 16, color), label), item.Text,
                    () => { close(); item.Change(); }, item.Active ? Tone.Accent : Tone.Soft).Named("Menu." + item.Id);
                button.Height = 45;
                button.CornerRadius = new CornerRadius(10);
                button.BorderBrush = item.Active ? kit.Accent : Brushes.Transparent;
                button.BorderThickness = new Thickness(item.Active ? .8 : 0);
                Grid.SetColumn(button, index);
                grid.Children.Add(button);
            }
            Content.Children.Add(grid.Margin(2, 3));
        }
        private Button Build(Control content, string title, Action action, string id, bool selected, int height)
        {
            var button = kit.Surface(content, title, () => { close(); action(); }, selected ? Tone.Accent : Tone.Plain).Named("Menu." + id);
            button.MinHeight = height;
            button.CornerRadius = new CornerRadius(9);
            button.Padding = new Thickness(9, 4);
            button.GotFocus += (_, e) => { if (e.NavigationMethod is NavigationMethod.Directional or NavigationMethod.Tab) button.Background = kit.Hover; };
            button.LostFocus += (_, _) => button.Background = selected ? kit.Tint : Brushes.Transparent;
            return button;
        }
    }
}
