using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using Tabler.Avalonia;
using static Posyra.Chatlet.Core.Tr;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>Both the title bar and the one-line editor expose the same retention state.</summary>
internal sealed class SessionButton
{
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly TablerIcon _icon;
    private readonly TextBlock? _label;
    public Button Control { get; }

    public SessionButton(ChatBridge bridge, Kit kit, int size, bool inline = false)
    {
        _bridge = bridge;
        _kit = kit;
        _icon = kit.Icon(Glyph.Ghost, 15, kit.Muted);
        var body = Kit.Row(4, _icon);
        body.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        if (!inline)
        {
            _label = kit.Text(null, 11.5, kit.Muted, FontWeight.Medium);
            body.Children.Add(_label);
        }
        Control = kit.Surface(body, "", () => bridge.Run(Intent.SwitchSession))
            .Named(inline ? "InlineSession" : "Session");
        Control.Height = size;
        Control.CornerRadius = new CornerRadius(size / 2d);
        if (inline) Control.Width = size;
        else Control.Padding = new Thickness(8, 0);
        Refresh();
    }

    public void Refresh()
    {
        var data = _bridge.Current.Data;
        var temporary = data.Metadata.IsTemporary;
        var label = temporary ? Of("临时", "Temp") : Of("持久", "Saved");
        var tip = !_bridge.CanSwitchSession ? Of("会话处理中，完成后即可切换", "Wait for this conversation to finish") :
            temporary ? Of("临时会话 · 保存为持久会话", "Temporary chat · Keep this conversation") :
            data.HasHistory ? Of("持久会话 · 新建临时会话，原记录与草稿保留", "Saved chat · Start a temporary chat, keeping this history and draft") :
            Of("持久会话 · 切换为临时会话", "Saved chat · Switch to temporary");
        _kit.SetTone(Control, temporary ? Tone.Accent : Tone.Soft);
        _icon.Kind = temporary ? Glyph.Ghost : Glyph.DeviceFloppy;
        _icon.Foreground = temporary ? _kit.Accent : _kit.Muted;
        if (_label is not null)
        {
            _label.Text = label;
            _label.Foreground = _icon.Foreground;
        }
        Control.IsEnabled = _bridge.CanSwitchSession;
        AutomationProperties.SetName(Control, tip);
        HintTip.Set(Control, tip + (OperatingSystem.IsMacOS() ? "  ⌘G" : "  Ctrl+G"));
    }

    public static Button Hide(ChatBridge bridge, Kit kit, int size, bool inline = false)
    {
        var hint = Of("隐藏浮语", "Hide Chatlet") + (OperatingSystem.IsMacOS() ? "  ⌘W" : "  Ctrl+W");
        var button = kit.Button(Glyph.X, null, hint, () => bridge.Run(Intent.Hide), height: size, iconSize: 16)
            .Named(inline ? "InlineHide" : "Hide");
        button.CornerRadius = new CornerRadius(size / 2d);
        return button;
    }
}
