using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Ui;

/// <summary>Build flyout content at invocation, when permissions, shortcuts and the active assistant are known.</summary>
internal sealed class ActionsMenu(Kit kit) : IDisposable
{
    public bool IsOpen => _flyout?.IsOpen == true;
    private Flyout? _flyout;

    public void Show(Control anchor, Action<RowsBuilder> populate, bool above = false)
    {
        Hide();
        var rows = new RowsBuilder(kit, Hide);
        populate(rows);
        var menu = new Flyout
        {
            Placement = above ? PlacementMode.Top : PlacementMode.BottomEdgeAlignedRight,
            Content = new Border { Background = kit.Paper, Child = Scroll(rows.Content), MaxHeight = 402, MaxWidth = 310 }
        };
        _flyout = menu;
        menu.Closed += Closed;
        menu.ShowAt(anchor);
        kit.Motion.Enter(rows.Content, above ? 3 : -3, scale: .99, duration: 135);
    }

    private void Closed(object? sender, EventArgs args)
    {
        if (sender is not Flyout f) return;
        f.Closed -= Closed;
        if (ReferenceEquals(_flyout, f)) _flyout = null;
        ReleaseRows(f);
    }

    public void Hide()
    {
        if (_flyout is not { } old) return;
        _flyout = null;
        old.Hide();
        old.Closed -= Closed;
        ReleaseRows(old);
    }

    private static void ReleaseRows(Flyout popup)
    {
        if (popup.Content is Border { Child: ScrollViewer viewport } frame)
        {
            viewport.Content = null;
            viewport.ClearValue(Avalonia.Input.KeyboardNavigation.TabOnceActiveElementProperty);
            frame.Child = null;
        }
        popup.Content = null;
    }

    public void Dispose() => Hide();

    internal sealed class RowsBuilder(Kit kit, Action close)
    {
        public StackPanel Content { get; } = Col(2);
        public void Break() => Content.Children.Add(kit.Divider().Margin(4, 3));
        public void Caption(string caption) => Content.Children.Add(kit.Text(caption, 11.5, kit.Muted, FontWeight.SemiBold).Margin(8, 3));
        public void Add(Glyph icon, string title, Action action, string id, string? hint = null, bool selected = false)
        {
            var label = kit.Text(title, 13, selected ? kit.Accent : kit.Ink);
            label.MaxWidth = 198;
            var content = Columns("Auto,*,Auto", 9, kit.Icon(icon, 16, selected ? kit.Accent : kit.Muted), label,
                kit.Text(hint, 11.5, kit.Muted));
            var button = kit.Surface(content, title, () => { close(); action(); }, selected ? Tone.Accent : Tone.Plain).Named("Menu." + id);
            button.MinHeight = 32;
            button.MinWidth = 186;
            button.CornerRadius = new CornerRadius(7);
            button.Padding = new Thickness(8, 5);
            Content.Children.Add(button);
        }
    }
}
