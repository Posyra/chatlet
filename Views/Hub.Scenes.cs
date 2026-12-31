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

internal sealed partial class Hub
{
    private static readonly ViewChoice[] Modes = [ViewChoice.Bubble, ViewChoice.Capsule, ViewChoice.Full, ViewChoice.Remember];
    private static readonly Scene[] AllScenes = Enum.GetValues<Scene>();
    private ViewChoice[]? _undo, _after;

    private Control ScenesCard()
    {
        var active = Id(_k.Button(Glyph.Check, Of("自动切换", "Automatic"), Of("启用或暂停场景规则", "Enable or pause scene rules"),
            () => _s.IsAutomatic = !_s.IsAutomatic, Tone.Accent, 29, 14), "Automatic");
        var title = Heading(Glyph.Route, Of("场景", "Scenes"), active);
        // A 260-DIP drawer needs room to distinguish Framelet questions from drafts even
        // in English. Keep the four actions aligned and let scene names use another line.
        var lanes = _breakpoint < 0 ? "*,31,31,31,31" : Narrow ? "*,36,36,36,36" : IsChinese ? "*,54,54,54,54" : "*,57,57,57,57";
        string[] labels = [Of("气泡", "Bubble"), Of("胶囊", "Capsule"), Of("完整", "Full"), Of("上次", "Last")];
        Glyph[] icons = [Glyph.MessageCircle, Glyph.CapsuleHorizontal, Glyph.ArrowsDiagonal, Glyph.History];
        var cells = Modes.Select((mode, i) =>
        {
            Control label = Narrow && !IsChinese ? _k.Icon(icons[i], 15, _k.Muted) : _k.Text(labels[i], 11.5, _k.Muted, FontWeight.Medium).Center();
            HintTip.Set(label, Scenes.Label(mode));
            return label;
        }).ToArray();
        var titles = Columns(lanes, 0, [_k.Text(Of("对话入口", "Open from"), 12, _k.Muted), .. cells]);
        titles.Margin = new Thickness(5, 0, 0, 1);
        var table = Col(3, titles);
        foreach (var scene in AllScenes)
        {
            if (scene is Scene.FrameletSend or Scene.Image or Scene.Activation) table.Children.Add(_k.Divider().Margin(3, 2));
            var name = Scenes.Label(scene);
            var label = _k.Text(name, 12.5, _k.Ink, wrap: _sidebar && Narrow);
            if (_sidebar && Narrow) label.LineHeight = 16;
            HintTip.Set(label, name);
            Control source = Narrow ? label : Columns("Auto,*", 7, _k.Icon(SceneIcon(scene), 15, _k.Muted), label);
            source.Margin = new Thickness(5,0,5,0);
            var row = new Button[Modes.Length];
            for (var i = 0; i < Modes.Length; i++)
            {
                var index = i;
                var mode = Modes[i];
                var hint = $"{name} · {Scenes.Label(mode)}";
                var button = Id(_k.Button(Glyph.Circle, null, hint, () => _s.Choose(scene, mode), Tone.Plain, 30, 14), $"Scene.{scene}.{mode}");
                button.Width = double.NaN;
                button.Margin = new Thickness(2,0);
                var mark = (Tabler.Avalonia.TablerIcon)((StackPanel)button.Content!).Children[0];
                _refresh.Add(() =>
                {
                    var selected = _s.Choice(scene) == mode;
                    _k.SetTone(button, selected ? Tone.Accent : Tone.Plain);
                    mark.Kind = selected ? Glyph.Check : Glyph.Circle;
                    mark.Foreground = selected ? _k.Accent : _k.Faint;
                    mark.Opacity = selected ? 1 : .57;
                    button.IsTabStop = selected;
                    AutomationProperties.SetHelpText(button, selected ? Of("已选", "Selected") : "");
                });
                button.KeyDown += (_, key) =>
                {
                    if (key.KeyModifiers != KeyModifiers.None || key.Key is not (Key.Left or Key.Right)) return;
                    var next = (index + (key.Key == Key.Left ? -1 : 1) + Modes.Length) % Modes.Length;
                    _s.Choose(scene, Modes[next]);
                    row[next].Focus(NavigationMethod.Directional);
                    key.Handled = true;
                };
                row[i] = button;
            }
            table.Children.Add(Columns(lanes, 0, [source, .. row]));
        }
        var foot = _k.Text(null, 11.5, _k.Muted, wrap: true);
        _refresh.Add(() =>
        {
            _k.SetTone(active, _s.IsAutomatic ? Tone.Accent : Tone.Soft);
            var body = (StackPanel)active.Content!;
            ((Tabler.Avalonia.TablerIcon)body.Children[0]).Kind = _s.IsAutomatic ? Glyph.Check : Glyph.PlayerPause;
            ((TextBlock)body.Children[1]).Text = _s.IsAutomatic ? Of("自动切换", "Automatic") : Of("已暂停", "Paused");
            table.Opacity = _s.IsAutomatic ? 1 : .65;
            foot.Text = _s.IsAutomatic ? Of("「上次」沿用最近手动选择的视图。", "Last uses the view you most recently chose by hand.") :
                Of("自动切换已暂停。修改会保留，仍可手动切换。", "Rules are paused. Changes are saved. You can still switch by hand.");
        });
        var area = Col(11, title, table, _k.Divider(), Presets(), foot);
        return _k.Card(area, padding: Narrow ? 11 : 15);
    }

    private Control Presets()
    {
        var bar = new WrapPanel { ItemSpacing = 5, LineSpacing = 4 };
        void Add(string key, string label, string hint, Func<Scene,ViewChoice> select)
        {
            bar.Children.Add(Id(_k.Button(null, label, hint, () =>
            {
                var current = AllScenes.Select(_s.Choice).ToArray();
                var next = AllScenes.Select(select).ToArray();
                if (current.SequenceEqual(next)) return;
                _undo = current;
                _after = next;
                foreach (var scene in AllScenes) _s.Choose(scene, select(scene));
            }, Tone.Soft, 29), "Preset." + key));
        }
        var defaults = new ChatletSettings();
        Add("Default", Of("推荐", "Default"), Of("恢复默认场景，不改动外观或快捷键", "Restore the default scenes only"), defaults.Choice);
        Add("Read", Of("划词与截图", "Text & shots"), Of("划词、截图和帧贴用气泡，其余用完整聊天", "Use a bubble for selected text, screenshots and Framelet only"),
            scene => scene is Scene.Selection or Scene.Screenshot or Scene.FrameletDraft or Scene.FrameletSend ? ViewChoice.Bubble : ViewChoice.Full);
        Add("Bubble", Of("全用气泡", "All bubbles"), Of("所有场景优先使用气泡", "Prefer a bubble for every scene"), _ => ViewChoice.Bubble);
        var undo = Id(_k.Button(Glyph.ArrowBackUp, null, Of("撤销上次预设", "Undo preset"), () =>
        {
            if (_undo is null || _after?.SequenceEqual(AllScenes.Select(_s.Choice)) != true) return;
            foreach (var (scene, choice) in AllScenes.Zip(_undo)) _s.Choose(scene, choice);
            _undo = _after = null;
            Refresh();
        }, Tone.Plain, 29, 16), "Preset.Undo");
        _refresh.Add(() =>
        {
            if (_after is not null && !_after.SequenceEqual(AllScenes.Select(_s.Choice))) _undo = _after = null;
            undo.IsEnabled = _undo is not null;
        });
        bar.Children.Add(undo);
        return bar;
    }

    private static Glyph SceneIcon(Scene scene) => scene switch
    {
        Scene.Selection => Glyph.TextScan2, Scene.Screenshot => Glyph.Screenshot,
        Scene.FrameletDraft => Glyph.PhotoEdit, Scene.FrameletSend => Glyph.PhotoUp,
        Scene.Element => Glyph.Focus2, Scene.Image => Glyph.Photo, Scene.File => Glyph.FileText,
        Scene.Activation => Glyph.Keyboard, Scene.Temporary => Glyph.Ghost,
        Scene.Resume => Glyph.History, _ => Glyph.MessagePlus
    };
}
