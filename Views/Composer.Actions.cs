using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Everywhere.AI;
using Everywhere.StrategyEngine;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

internal sealed partial class Composer
{
    private readonly Button _screen, _effort;
    private readonly StackPanel _right;
    private bool _canThink;
    private bool CanEditCurrentDraft => !_disposed && !IsComposing && _draft == _bridge.Current.Input.ActiveDraft &&
        !_bridge.HasRequest && !_bridge.IsPicking && !_bridge.Manager.CaptureNavigationSnapshot().WasSwitching;
    private bool CanAskNow => !_bridge.NeedsFull && _model.CanSendDraft && string.IsNullOrWhiteSpace(_model.ChatInputAreaText) &&
        _model.SelectedStrategy is null && !_model.IsBusy && _draft?.Attachments.Count > 0;

    public void ShowPrompts() => ShowPrompts(false);

    private void ShowPrompts(bool more)
    {
        if (_disposed || !_prompts.IsVisible || !CanEditCurrentDraft) return;
        var original = _draft;
        var input = original!.Attachments.ToArray();
        var assistant = _model.SelectedCustomAssistant;
        var modelId = assistant?.Configuration.ModelId;
        var send = CanAskNow && _bridge.Settings.SendSelectedStrategy;
        var arrows = CanAskNow && !send && _bridge.Settings.HasStrategySendButton;
        _menu.Show(_prompts, rows =>
        {
            if (_bridge.Settings.HasStrategies && _model.StrategiesSnapshot is { Count: > 0 } strategies)
            {
                rows.Caption(send ? Of("快捷指令 · 点按即发送", "Quick actions · send on click") :
                    arrows ? Of("点名称编辑 · 点 ↑ 直接发送", "Select to edit · ↑ to send now") : Of("快捷指令", "Quick actions"));
                // Keep the three universal host actions in reach. The next two entries adapt
                // to the attachment, and all additional strategies remain on the second page.
                var ranked = strategies.OrderBy(x => x.Id.Split('.')[^1] switch
                {
                    "help" => 0, "summarize" => 1, "what-is-this" => 2, _ => 3
                }).ToArray();
                if (more) rows.Add(Glyph.ChevronLeft, Of("返回常用指令", "Back to quick actions"), ShowPrompts, "StrategyBack");
                var i = more ? 5 : 0;
                foreach (var strategy in more ? ranked.Skip(5) : ranked.Take(5))
                {
                    var badge = (i % 3) switch { 0 => _kit.Sky, 1 => _kit.Iris, _ => _kit.Mint };
                    var icon = new IconPresenter
                    {
                        Icon = strategy.Icon ?? Glyph.Bolt, IconSize = 17, Size = 20, Foreground = badge.Ink,
                        Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
                    };
                    var name = strategy.NameKey.ToString() ?? strategy.Id;
                    var description = strategy.DescriptionKey.ToString();
                    var selected = _model.SelectedStrategy?.Id == strategy.Id;
                    void Select(bool submit)
                    {
                        if (!CanEditCurrentDraft || !_bridge.Settings.HasStrategies || _draft != original || !input.SequenceEqual(_draft!.Attachments) ||
                            submit && (!CanAskNow || assistant != _model.SelectedCustomAssistant || modelId != assistant?.Configuration.ModelId ||
                                (arrows ? !_bridge.Settings.HasStrategySendButton : !_bridge.Settings.SendSelectedStrategy)) ||
                            _model.StrategiesSnapshot?.FirstOrDefault(x => x.Id == strategy.Id) is not { } live)
                        {
                            _alert(Of("上下文已变化，请重新选择", "Context changed. Select the action again."));
                            return;
                        }
                        if (selected && _model.SelectedStrategy?.Id == live.Id) _model.SelectedStrategy = null;
                        else
                        {
                            if (!ChatBridge.Execute(_model.SelectStrategyCommand, live)) return;
                            if (submit && _model.SelectedStrategy == live && _model.CanSendDraft) _bridge.Submit();
                        }
                        Refresh();
                        FocusEditor(true);
                    }
                    var option = rows.Detail(icon, name, description, () => Select(send), "Strategy" + ++i, badge, selected,
                        arrows ? (Of($"立即发送「{name}」", $"Send “{name}” now"), () => Select(true)) : null);
                    if (!string.IsNullOrWhiteSpace(description)) HintTip.Set(option, Transcript.Short(description, 220));
                }
                if (more) return;
                if (ranked.Length > 5) rows.Add(Glyph.Dots, Of("其他快捷指令", "More actions"), () => ShowPrompts(true), "MoreStrategies", $"+{ranked.Length - 5}");
                if (_bridge.Settings.HasQuickPrompts) rows.Break();
            }
            if (!_bridge.Settings.HasQuickPrompts) return;
            rows.Caption(Of("快捷追问 · 放入草稿", "Quick follow-ups · draft only"));
            var index = 1;
            foreach (var prompt in FollowUp.From(_bridge.Settings))
            {
                rows.Add(Glyph.ArrowUpRight, Transcript.Short(prompt.Label, 40), () =>
                {
                    if (_draft == original) Append(prompt.Text);
                }, "Prompt" + index);
                HintTip.Set(rows.Content.Children[^1], Transcript.Short(prompt.Text, 180));
                index++;
            }
        }, true, width: 294);
    }

    private void UpdateBar()
    {
        var compact = _minimal == true;
        var width = Bounds.Width > 0 ? Bounds.Width : _bridge.Settings.BubbleWidth - 16;
        _screen.IsVisible = _bridge.Settings.HasScreenPicker && (!compact || width >= 430);
        _prompts.IsVisible = _bridge.Settings.HasQuickPrompts || _bridge.Settings.HasStrategies && _model.StrategiesSnapshot is { Count: > 0 };
        _effort.IsVisible = !compact && _bridge.Settings.HasReasoningPicker && _canThink && width >= 338;
        _expand.IsVisible = compact;
        _prompts.IsVisible &= !compact || width >= 359;
        _expand.Width = _more.Width = width < 362 ? 25 : 28;
        _right.Spacing = width < 392 ? 0 : 2;
        // Preserve room for the draft, including narrow themes, long model names and a running Stop button.
        _meter.MaxWidth = compact || width < 358 ? 30 : 84;
        _meter.ClipToBounds = true;
        _assistant.MaxWidth = Math.Clamp(width - 203, 78, 232);
    }

    private void UpdateEffort()
    {
        var current = _model.SelectedCustomAssistant;
        ReasoningResolution? resolution = current?.EffectiveReasoningOptions is { } options ? options.ResolveReasoning(current.Configuration) : null;
        _canThink = resolution is { CanToggle: true } or { EffortValues.Count: > 0 };
        if (_canThink && resolution is { } value)
        {
            var caption = Of("思考等级", "Reasoning") + " · " + EffortName(value);
            HintTip.Set(_effort, caption);
            AutomationProperties.SetName(_effort, caption);
            _kit.SetTone(_effort, value.Mode == ReasoningMode.Enabled ? Tone.Accent : Tone.Plain);
        }
        UpdateBar();
    }

    private static string EffortName(ReasoningResolution value) => value.Mode switch
    {
        ReasoningMode.Disabled => Of("关闭", "Off"),
        ReasoningMode.Enabled => value.EffectiveEffort ?? Of("开启", "On"),
        _ => Of("跟随模型", "Model default")
    };

    public void ShowModels(Control anchor)
    {
        if (!_bridge.Settings.HasAssistantPicker || IsComposing) return;
        var settings = _model.Settings.Model;
        var current = _model.SelectedCustomAssistant;
        var original = _draft;
        _menu.Show(anchor, rows =>
        {
            rows.Caption(Of("切换助手与模型", "Assistant and model"));
            var index = 0;
            foreach (var assistant in settings.CustomAssistants)
            {
                var label = assistant.Name ?? assistant.Configuration.ModelId ?? Of("未命名助手", "Unnamed assistant");
                var model = assistant.Configuration.ModelId;
                rows.Detail(_kit.Icon(Glyph.Robot, 17, _kit.Accent), label, model == label ? null : model, () =>
                {
                    if (_draft != original || !TrySelectAssistant(assistant)) return;
                    Refresh();
                    FocusEditor();
                }, "Model" + ++index, _kit.Main, current == assistant);
            }
            if (current is null && settings.CustomAssistants.Count == 0)
                rows.Add(Glyph.Settings, Of("配置助手", "Set up an assistant"), () => ChatBridge.Execute(_assistant.OpenAssistantsSettingsCommand), "Setup");
        }, width: 276);
    }

    public void AddModelActions(ActionsMenu.RowsBuilder rows, Button anchor)
    {
        var current = _model.SelectedCustomAssistant;
        if (_bridge.Settings.HasAssistantPicker)
            rows.Add(Glyph.Robot, Of("切换模型", "Switch model"), () => ShowModels(anchor), "Models", current?.Name);
        if (_canThink && _bridge.Settings.HasReasoningPicker && current?.EffectiveReasoningOptions is { } options)
            rows.Add(Glyph.Brain, Of("思考等级", "Reasoning"), () => ShowEffort(anchor), "Effort", EffortName(options.ResolveReasoning(current.Configuration)));
    }

    public void ShowEffort(Control? anchor = null)
    {
        if (!_canThink || !_bridge.Settings.HasReasoningPicker || IsComposing) return;
        var assistant = _model.SelectedCustomAssistant;
        if (assistant?.EffectiveReasoningOptions is not { } options) return;
        var original = _draft;
        var modelId = assistant.Configuration.ModelId;
        var resolution = options.ResolveReasoning(assistant.Configuration);
        void Apply(string? effort, ReasoningToggleState state)
        {
            if (!CanEditCurrentDraft || _draft != original || _model.SelectedCustomAssistant != assistant ||
                assistant.Configuration.ModelId != modelId || assistant.EffectiveReasoningOptions != options) return;
            if (!EffortChoices.TryApply(options, assistant.Configuration, effort, state))
                _alert(Of("模型能力已变更，请重新选择", "Model options changed. Choose again."));
            UpdateEffort();
            FocusEditor();
        }
        _menu.Show(anchor ?? _effort, rows =>
        {
            rows.Caption(Of("思考等级", "Reasoning") + " · " + assistant.Name);
            if (resolution.CanToggle)
            {
                rows.Add(Glyph.Power, Of("关闭", "Off"), () => Apply(null, ReasoningToggleState.Off), "Effort.Off", selected: resolution.Mode == ReasoningMode.Disabled);
                rows.Add(Glyph.AdjustmentsHorizontal, Of("跟随模型", "Model default"), () => Apply(null, ReasoningToggleState.Default),
                    "Effort.Default", selected: resolution.Mode == ReasoningMode.Default);
                if (resolution.EffortValues.Count == 0)
                    rows.Add(Glyph.Brain, Of("开启", "On"), () => Apply(null, ReasoningToggleState.On), "Effort.On", selected: resolution.Mode == ReasoningMode.Enabled);
                else rows.Break();
            }
            var index = 0;
            foreach (var value in resolution.EffortValues)
                rows.Add(Glyph.Brain, value, () => Apply(value, ReasoningToggleState.On), "Effort." + ++index,
                    selected: resolution.EffectiveEffort == value && resolution.Mode == ReasoningMode.Enabled);
        }, above: anchor is null, width: 232);
    }
}
