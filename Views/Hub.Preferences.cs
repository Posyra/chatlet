using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

internal sealed partial class Hub
{
    private Control AppearanceCard()
    {
        var colors = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
        foreach (var palette in Enum.GetValues<PaletteChoice>().OrderByDescending(p => p == PaletteChoice.Everywhere))
        {
            var selected = palette == _s.Palette;
            var color = _k.Sample(palette);
            var label = palette switch
            {
                PaletteChoice.Everywhere => Of("跟随 Everywhere 配色", "Everywhere colors"),
                PaletteChoice.Mint => Of("薄荷青", "Mint"), PaletteChoice.Sky => Of("晴空蓝", "Sky"),
                PaletteChoice.Iris => Of("鸢尾紫", "Iris"), PaletteChoice.Peach => Of("蜜桃粉", "Peach"),
                PaletteChoice.Amber => Of("琥珀金", "Amber"), _ => Of("雾岩灰", "Slate")
            };
            var chip = new Border { Background = color, CornerRadius = new CornerRadius(12), Width = 21, Height = 21,
                Child = selected ? _k.Icon(Glyph.Check, 15, _k.OnSolid) : null };
            var button = Id(_k.Surface(chip, label, () => _s.Palette = palette), "Swatch." + palette);
            button.Padding = new Thickness(4);
            button.CornerRadius = new CornerRadius(16);
            button.BorderThickness = new Thickness(1);
            button.BorderBrush = selected ? color : Brushes.Transparent;
            HintTip.Set(button, label);
            colors.Children.Add(button);
        }
        var theme = Options("Theme", Of("明暗", "Theme"), () => _s.Theme, v => _s.Theme = v,
            [Of("跟随", "Auto"), Of("浅色", "Light"), Of("深色", "Dark")]);
        var density = Options("Density", Of("间距", "Density"), () => _s.Density, v => _s.Density = v,
            [Of("紧凑", "Compact"), Of("舒展", "Roomy")]);
        var motion = Options("Motion", Of("动效", "Motion"), () => _s.Motion, v => _s.Motion = v,
            [Of("跟随", "Auto"), Of("完整", "Full"), Of("轻柔", "Soft"), Of("关闭", "Off")]);
        var dimensions = _k.Text(null, 12, _k.Muted);
        _refresh.Add(() => dimensions.Text = _s.IsAutoHeight
            ? Of($"宽 {_s.BubbleWidth} · 最高 {_s.BubbleHeight}", $"{_s.BubbleWidth} wide · {_s.BubbleHeight} max")
            : $"{_s.BubbleWidth} × {_s.BubbleHeight}");
        return _k.Card(Col(9, Heading(Glyph.Palette, Of("外观", "Style"), dimensions), Line(Of("配色", "Accent"), colors), theme, density, motion));
    }

    private Control PositionCard()
    {
        var position = _k.Text(null, 12.5, _k.Accent, FontWeight.SemiBold);
        Button chooser = null!;
        chooser = Id(_k.Surface(Columns("*,Auto", 5, position, _k.Icon(Glyph.ChevronDown, 14, _k.Accent)), Of("选择自动弹出位置", "Choose a starting position"),
            () => _menu?.Show(chooser, rows =>
            {
                foreach (var anchor in Enum.GetValues<AnchorChoice>())
                    rows.Add(anchor == _s.Anchor ? Glyph.Check : Glyph.Focus2, Location(anchor), () => _s.Anchor = anchor, "Anchor." + anchor, selected: anchor == _s.Anchor);
            }), Tone.Accent), "Position");
        chooser.Padding = new Thickness(10, 6);
        chooser.MinHeight = 30;
        _refresh.Add(() => position.Text = Location(_s.Anchor));
        var edge = Options("Edge", Of("靠边", "At edge"), () => _s.Edge, v => _s.Edge = v,
            [Of("吸附", "Snap"), Of("自由", "Free"), Of("收起", "Fold")]);
        var blur = Options("Blur", Of("点外部", "Outside"), () => _s.OnBlur == BlurChoice.Hide ? BlurChoice.Hide :
            _s.FoldOnOutsideClick || _s.OnBlur == BlurChoice.Fold ? BlurChoice.Fold : BlurChoice.Keep, v =>
            {
                _s.FoldOnOutsideClick = v == BlurChoice.Fold;
                _s.OnBlur = v == BlurChoice.Hide ? BlurChoice.Hide : BlurChoice.Keep;
            },
            [Of("保留", "Keep"), Of("收起", "Fold"), Of("隐藏", "Hide")]);
        return _k.Card(Col(10, Heading(Glyph.Focus2, Of("位置与停靠", "Placement")), Line(Of("弹出", "Start at"), chooser), edge, blur));
    }

    private static string Location(AnchorChoice anchor) => anchor switch
    {
        AnchorChoice.Pointer => Of("指针附近", "Near the pointer"), AnchorChoice.Chat => Of("完整聊天旁", "Beside full chat"),
        AnchorChoice.Last => Of("上次停靠处", "Last position"), AnchorChoice.TopLeft => Of("左上角", "Top left"),
        AnchorChoice.TopRight => Of("右上角", "Top right"), AnchorChoice.BottomLeft => Of("左下角", "Bottom left"),
        AnchorChoice.BottomRight => Of("右下角", "Bottom right"), _ => Of("屏幕中央", "Screen center")
    };

    private Control Line(string label, Control body) => Columns(IsChinese ? "42,*" : "61,*", 6, _k.Text(label, 12.5, _k.Muted), body);

    private Control Options<T>(string id, string name, Func<T> value, Action<T> choose, string[] labels) where T : struct, Enum
    {
        var options = Enum.GetValues<T>();
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(',', options.Select(_ => "*"))), ColumnSpacing = 3 };
        foreach (var (option, i) in options.Select((option, i) => (option, i)))
        {
            var button = Id(_k.Button(null, labels[i], $"{name} · {labels[i]}", () => choose(option), Tone.Soft, 30), $"{id}.{option}");
            button.Padding = new Thickness(2, 0);
            Grid.SetColumn(button, i);
            _refresh.Add(() => _k.SetTone(button, value().Equals(option) ? Tone.Accent : Tone.Soft));
            row.Children.Add(button);
        }
        return Line(name, row);
    }

    private Control Connections()
    {
        Button Link(Glyph icon, string title, string action, string key, Intent intent, bool available)
        {
            var state = available ? Of("已连接", "Connected") : Of("未启用", "Inactive");
            var status = _k.Text(state, 11.5, available ? _k.Accent : _k.Muted, FontWeight.Medium);
            var label = _k.Text(title, 12.5, _k.Ink, FontWeight.Medium);
            var line = Columns("Auto,*,Auto,Auto", 7, _k.Icon(icon, 16, _k.Muted), label, status, _k.Icon(available ? Glyph.ArrowUpRight : Glyph.Minus, 15, _k.Muted));
            var button = Id(_k.Surface(line, title + " · " + state, () => _session.Bridge.Run(intent), Tone.Soft), key);
            button.MinHeight = 34;
            button.Padding = new Thickness(9, 5);
            button.IsEnabled = available;
            HintTip.Set(button, available ? action : Of("可选模组，单独使用浮语无需安装", "Optional. Chatlet works without this mod."));
            return button;
        }
        return _k.Card(Col(8, Heading(Glyph.Puzzle, Of("模组联动", "Companions")),
            Link(Glyph.ChartPie, Of("上下文洞察", "Context Insight"), Of("在完整聊天中打开洞察", "View insights in full chat"), "Insights", Intent.Insights, _insights),
            Link(Glyph.Screenshot, Of("帧贴", "Framelet"), Of("打开帧贴工作台", "Open Framelet"), "Framelet", Intent.Framelet, _framelet)));
    }
}
