using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AvaloniaEdit;
using Everywhere.AI;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.StrategyEngine;
using Everywhere.ViewModels;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>A compact arrangement of the host editor and attachments. One live input state, including edits and strategies.</summary>
internal sealed partial class Composer : Border, IDisposable
{
    public bool IsComposing => _editor.IsComposing;
    public Control Grip { get; }
    public Button MenuAnchor => _more;
    public void SaveCursor()
    {
        if (!_disposed && _draft == _bridge.Current.Input.ActiveDraft) _bridge.Bookmark.Save(_draft, _editor);
    }
    public void RestoreCursor()
    {
        if (!_disposed && _draft == _bridge.Current.Input.ActiveDraft) _bridge.Bookmark.Restore(_draft, _editor);
    }
    public event Action? SizeRequested;
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly ChatTextEditor _editor;
    private readonly ChatAttachmentItemsControl _attachments;
    private readonly ScrollViewer _strip;
    private readonly StackPanel _attachmentArea;
    private readonly Grid _selection;
    private readonly TextBlock _selectionCount;
    private readonly Button _addElement;
    private readonly ChatCustomAssistantSelector _assistant;
    private readonly Func<string, bool> _details;
    private readonly Button _meter;
    private readonly Button _send, _stop, _add, _prompts, _expand, _more;
    private readonly Grid _rows;
    private readonly SessionButton _session;
    private readonly Button _hide;
    private readonly ActionsMenu _menu;
    private readonly Action<string> _alert;
    private readonly ChatWindowViewModel _model;
    private ChatInputDraft? _draft;
    private bool _updating, _disposed;
    private bool? _minimal;
    private Glyph? _glyph;

    public Composer(ChatBridge bridge, Kit kit, ActionsMenu menu, Action<Button> openMenu, Action<string> alert, Func<string, bool> details)
    {
        _bridge = bridge;
        _kit = kit;
        _menu = menu;
        _alert = alert;
        _details = details;
        var usage = Of("上下文洞察", "Context Insight");
        _meter = kit.Surface(new Border(), usage, () => { if (!details("overview")) bridge.Run(Intent.Insights); }).Named("Meter");
        _meter.Padding = new Thickness(3, 1);
        _meter.CornerRadius = new CornerRadius(14);
        _meter.IsVisible = false;
        HintTip.Set(_meter, usage);
        _model = bridge.Model;
        var compact = bridge.Settings.Density == DensityChoice.Compact;
        _editor = new ChatTextEditor
        {
            MaxLength = ChatWindowViewModel.ChatInputAreaTextMaxLength,
            FontSize = 14, Foreground = kit.Ink, VerticalAlignment = VerticalAlignment.Center,
            LeadingContentTemplate = bridge.Host.FindControl<ChatInputArea>("ChatInputArea")?.LeadingContentTemplate
        }.Named("Editor");
        AutomationProperties.SetName(_editor, Of("聊天草稿", "Chat draft"));
        _editor.PropertyChanged += EditorChanged;
        _editor.AddHandler(KeyDownEvent, EditorKeyDown, RoutingStrategies.Tunnel);
        _editor.AddHandler(TextBox.PastingFromClipboardEvent, OnPaste);
        _attachments = AttachmentTile.Strip(bridge, kit);
        _strip = Scroll(_attachments);
        _strip.MaxHeight = 96;
        _strip.Margin = new Thickness(7, 4, 7, 5);
        _assistant = new ChatCustomAssistantSelector { MaxWidth = 194, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center, ItemsSource = _model.Settings.Model.CustomAssistants }.Named("Assistant");
        _assistant.PropertyChanged += AssistantChanged;
        _model.PropertyChanged += ModelChanged;
        var buttonSize = compact ? 29 : 33;
        _add = kit.Button(Glyph.Plus, null, Of("添加附件", "Add an attachment"), ShowAttachments, height: buttonSize, iconSize: 18).Named("Add");
        _screen = kit.Button(Glyph.Focus2, null, Of("从屏幕选择元素", "Pick a screen element"), () => bridge.Run(Intent.Pick), height: buttonSize, iconSize: 18).Named("Screen");
        _effort = kit.Button(Glyph.Brain, null, Of("思考等级", "Reasoning"), () => ShowEffort(), height: buttonSize, iconSize: 17).Named("Effort");
        _prompts = kit.Button(Glyph.Bolt, null, Of("快捷指令与追问", "Quick actions and follow-ups"), ShowPrompts, height: buttonSize).Named("Prompts");
        _send = kit.Button(Glyph.ArrowUp, null, Of("发送", "Send"), () => Submit(false), Tone.Solid, buttonSize + 2, 19).Named("Send");
        _stop = kit.Button(Glyph.PlayerStop, null, Of("停止回复", "Stop generating"), () => ChatBridge.Execute(_model.CancelCommand), Tone.Solid,
            buttonSize + 2, 14).Named("Stop");
        _expand = kit.Button(Glyph.ArrowsMaximize, null, Of("完整聊天", "Full chat"), () => bridge.Run(Intent.Full), height: buttonSize).Named("InlineFull");
        _more = kit.Button(Glyph.Dots, null, Of("更多选项", "More options"), () => openMenu(_more!), height: buttonSize).Named("InlineMore");
        foreach (var button in new[] { _send, _stop, _add, _prompts, _expand, _more, _screen, _effort }) button.CornerRadius = new CornerRadius(20);
        _session = new SessionButton(bridge, kit, buttonSize - 3, inline: true);
        _hide = SessionButton.Hide(bridge, kit, buttonSize - 3, inline: true);
        _right = Row(2, _effort, _screen, _prompts, _session.Control, _more, _expand, _meter, _send, _stop, _hide);
        _right.VerticalAlignment = VerticalAlignment.Center;
        Grip = new Border { Child = Brand.Mark(24), Padding = new Thickness(3, 0), Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.SizeAll) }.Named("ComposerGrip");
        _rows = Columns("Auto,Auto,*,Auto", 3, Grip, _add, _assistant, _right);
        _selectionCount = kit.Text(null, 12, kit.Accent, FontWeight.Medium);
        _addElement = kit.Button(Glyph.Focus2, Of("再选一个", "Pick another"), Of("继续从屏幕选择元素", "Pick another element"),
            () => bridge.Run(Intent.Pick), Tone.Soft, 26, 14).Named("Selection.Add");
        var done = kit.Button(Glyph.Check, Of("完成", "Done"), Of("结束选取并继续编辑", "Finish picking and return to the editor"), () =>
        {
            if (_draft?.Attachments.OfType<VisualElementAttachment>().LastOrDefault(item => item is not TextSelectionAttachment) is not { } element) return;
            _bridge.FinishSelection(element);
            Refresh();
            FocusEditor();
        }, Tone.Accent, 26, 14).Named("Selection.Done");
        done.Padding = _addElement.Padding = new Thickness(7, 0);
        _selection = Columns("*,Auto,Auto", 5, _selectionCount, _addElement, done).Named("Selection");
        _selection.Margin = new Thickness(7, 0, 6, 3);
        _selection.IsVisible = false;
        _attachmentArea = Col(2, _strip, _selection);
        _rows.RowSpacing = 2;
        Grid.SetColumnSpan(_attachmentArea, 4);
        _rows.Children.Add(_attachmentArea);
        _rows.Children.Add(_editor);
        Child = _rows;
        CornerRadius = new CornerRadius(compact ? 14 : 17);
        BorderThickness = new Thickness(1);
        _rows.SizeChanged += Reflow;
        kit.Motion.Outline(this);
        _editor.PropertyChanged += FocusChanged;
        _stop.Content = new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(2.5), Background = kit.OnSolid, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ApplyLayout(false);
        Refresh();
    }

    public void SetMeter(Control? visual)
    {
        _meter.Content = visual;
        _meter.IsVisible = visual is not null;
        UpdateBar();
    }
    public void FocusMeter() { if (_meter.IsVisible) _meter.Focus(); else FocusEditor(); }

    public void ApplyLayout(bool minimal)
    {
        if (_minimal == minimal) return;
        _minimal = minimal;
        var compact = _bridge.Settings.Density == DensityChoice.Compact;
        // Keep the editor in the same visual tree. Reparenting it reloads the host editor,
        // which moves the selection to the end and can invalidate a non-empty selection.
        var toolbarRow = minimal ? 1 : 2;
        _rows.RowDefinitions = new RowDefinitions(minimal ? "Auto,Auto" : "Auto,Auto,Auto");
        _rows.ColumnSpacing = minimal ? 4 : 2;
        Grid.SetRow(Grip, toolbarRow);
        Grid.SetRow(_add, toolbarRow);
        Grid.SetRow(_assistant, toolbarRow);
        Grid.SetRow(_right, toolbarRow);
        Grid.SetRow(_attachmentArea, toolbarRow - 1);
        Grid.SetRow(_editor, minimal ? toolbarRow : 0);
        Grid.SetColumn(_editor, minimal ? 2 : 0);
        Grid.SetColumnSpan(_editor, minimal ? 1 : 4);
        _editor.Padding = minimal ? new Thickness(0, 4) : compact ? new Thickness(7, 5, 7, 4) : new Thickness(9, 7, 9, 6);
        Grip.IsVisible = _session.Control.IsVisible = _hide.IsVisible = _expand.IsVisible = _more.IsVisible = minimal;
        _assistant.IsVisible = !minimal && _bridge.Settings.HasAssistantPicker;
        _add.IsVisible = _bridge.Settings.HasAttachmentMenu;
        UpdateBar();
        Background = minimal ? Brushes.Transparent : _kit.Field;
        Padding = minimal ? new Thickness(6, 4, 7, 6) : new Thickness(compact ? 4 : 6);
        Outline();
    }

    private void FocusChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == IsKeyboardFocusWithinProperty) Outline();
    }

    private void Outline() => BorderBrush = _minimal == true ? Brushes.Transparent : _editor.IsKeyboardFocusWithin
        ? _kit.FocusedLine : _kit.Line;

    // Budget against the maximum bubble, not the animated frame. Otherwise
    // expanding the capsule can make the editor shrink and reflow in a loop.
    public void FitDraft(double room)
    {
        var compact = _bridge.Settings.Density == DensityChoice.Compact;
        var remaining = room - (compact ? 64 : 75) - (_selection.IsVisible ? 31 : 0);
        if (_attachmentArea.IsVisible)
        {
            remaining -= 11;
            _strip.MaxHeight = remaining >= 180 ? 96 : 46;
            remaining -= _strip.MaxHeight;
        }
        _editor.MaxHeight = Math.Clamp(remaining, 36, 142);
    }

    private void Reflow(object? sender, SizeChangedEventArgs args) { UpdateBar(); SizeRequested?.Invoke(); }

    private void ShowAttachments()
    {
        _menu.Show(_add, rows =>
        {
            rows.Add(Glyph.Screenshot, Of("截取区域", "Take screenshot"), () => _bridge.Run(Intent.Screenshot), "Screenshot");
            rows.Add(Glyph.Pointer, Of("拾取窗口或控件", "Pick an element"), () => _bridge.Run(Intent.Pick), "Pick");
            rows.Add(Glyph.Photo, Of("添加图片", "Attach images"), () => _bridge.Run(Intent.Image), "Image");
            rows.Add(Glyph.FilePlus, Of("添加文件", "Attach files"), () => _bridge.Run(Intent.File), "File");
            rows.Add(Glyph.Clipboard, Of("从剪贴板添加", "Attach from clipboard"), () => ChatBridge.Execute(_model.AddClipboardCommand), "Clipboard");
            if (_bridge.HasFramelet)
            {
                rows.Break();
                if (_bridge.FrameAction("probe"))
                {
                    rows.Caption(Of("帧贴", "Framelet"));
                    void Add(Glyph glyph, string title, string action) => rows.Add(glyph, title, () =>
                    {
                        // The attachment menu was a separate, focused window. Make this draft
                        // the input target again before Framelet acquires its history lease.
                        if (action == "attach-history" && CanEditCurrentDraft) FocusEditor();
                        if (!_bridge.FrameAction(action)) _alert(Of("暂时无法使用帧贴，请稍后重试", "Framelet is busy or unavailable"));
                    }, "Framelet." + action);
                    Add(Glyph.PhotoUp, Of("截图提问", "Ask about a screenshot"), "ask");
                    if (_bridge.FrameAction("can-attach"))
                    {
                        if (_bridge.FrameAction("can-attach-history"))
                            Add(Glyph.ClipboardText, Of("从剪贴板历史附加", "Attach from history"), "attach-history");
                        Add(Glyph.Paperclip, Of("截图标注后附加", "Capture and attach"), "attach");
                        Add(Glyph.ArrowsVertical, Of("滚动长截图后附加", "Stitch and attach"), "attach-scroll");
                    }
                    Add(Glyph.PhotoEdit, Of("截图并标注", "Capture and annotate"), "capture");
                    Add(Glyph.ArrowsVertical, Of("滚动长截图", "Scrolling capture"), "scroll");
                    Add(Glyph.Clipboard, Of("编辑剪贴板内容", "Edit clipboard contents"), "clipboard");
                    if (_bridge.FrameAction("can-repeat")) Add(Glyph.Refresh, Of("重截上次区域", "Capture last region again"), "repeat");
                }
                rows.Add(Glyph.Photo, Of("打开帧贴工作台", "Open Framelet"), () => _bridge.Run(Intent.Framelet), "Framelet");
            }
        }, true, width: 255, alignLeft: true);
    }

    public void Insert(string text)
    {
        if (_disposed || IsComposing || _draft != _bridge.Current.Input.ActiveDraft) return;
        if (text.Length + (_editor.Text?.Length ?? 0) > ChatWindowViewModel.ChatInputAreaTextMaxLength)
        {
            _alert(Of("文字超出输入上限", "Text exceeds the input limit"));
            return;
        }
        FocusEditor();
        _editor.SelectedText = text;
    }

    public void Append(string text, bool quote = false)
    {
        if (IsComposing || !_bridge.TryAppend(text, quote))
        {
            _alert(Of("请先完成输入，或缩短草稿", "Finish composing or shorten the draft"));
            return;
        }
        Refresh();
        FocusEditor(true);
    }

    public Action? CaptureHistoryFocus(Window owner)
    {
        if (!CanEditCurrentDraft || !_editor.IsKeyboardFocusWithin || _draft is not { } draft) return null;
        var navigation = _bridge.Manager.CaptureNavigationSnapshot();
        var text = draft.Text;
        var cursor = new DraftCursor();
        cursor.Save(draft, _editor);
        return () =>
        {
            // A picker may leave its original window active with no logical focus. A different
            // field, an edited draft or a changed selection belongs to the user or paste target.
            if (!owner.IsActive || owner.FocusManager?.GetFocusedElement() is not null || !CanEditCurrentDraft ||
                !_editor.IsEffectivelyEnabled || !_editor.IsEffectivelyVisible || _draft != draft || draft.Text != text ||
                _bridge.Manager.CaptureNavigationSnapshot() != navigation || TopLevel.GetTopLevel(_editor) != owner) return;
            FocusEditor();
            if (_editor.IsKeyboardFocusWithin && _editor.GetVisualDescendants().OfType<TextEditor>().FirstOrDefault()?.SelectionLength == 0)
                cursor.Restore(draft, _editor);
        };
    }

    public void FocusEditor(bool end = false)
    {
        if (_disposed || !_editor.IsEffectivelyVisible) return;
        _editor.Focus();
        if (end && _editor.GetVisualDescendants().OfType<TextEditor>().FirstOrDefault() is { } inner)
        {
            inner.CaretOffset = inner.Document.TextLength;
            inner.TextArea.Caret.BringCaretToView();
        }
    }

    public void Refresh()
    {
        if (!_disposed && _minimal == true) _session.Refresh();
        if (_disposed || _updating) return;
        _updating = true;
        try
        {
            var draft = _bridge.Current.Input.ActiveDraft;
            _draft = draft;
            if (_editor.Text != draft.Text) _editor.Text = draft.Text;
            if (!ReferenceEquals(_editor.LeadingContent, draft.SelectedStrategy)) _editor.LeadingContent = draft.SelectedStrategy;
            _attachments.ItemsSource = draft.Attachments;
            _attachmentArea.IsVisible = _strip.IsVisible = draft.Attachments.Count > 0;
            _selection.IsVisible = _bridge.Settings.ContinuePicking && draft.Attachments.LastOrDefault() is VisualElementAttachment latest and not TextSelectionAttachment &&
                !_bridge.IsReviewed(latest);
            if (_selection.IsVisible)
            {
                var n = draft.Attachments.Count(a => a is VisualElementAttachment and not TextSelectionAttachment);
                _selectionCount.Text = Of($"已选 {n} 个元素", $"{n} selected");
                _addElement.IsEnabled = draft.Attachments.Count < _model.PersistentState.MaxChatAttachmentCount && _model.PickVisualElementCommand.CanExecute(null);
            }
            _assistant.SelectedItem = _model.SelectedCustomAssistant;
            _editor.PlaceholderText = _model.IsBusy ? Of("继续输入，排队或引导…", "Queue or steer…") :
                _bridge.Current.Data.HasHistory ? Of("接着问…", "Ask a follow-up…") : Of("问问 Everywhere…", "Ask Everywhere…");
            _stop.IsVisible = _model.IsBusy;
            _send.IsVisible = _model.IsPrimaryButtonVisible;
            _send.IsEnabled = _model.IsPrimaryButtonEnabled;
            UpdateEffort();
            var (icon, label) = _model.PrimaryComposerMode switch
            {
                ChatComposerPrimaryMode.Resume => (Glyph.PlayerPlay, Of("继续生成", "Resume")),
                ChatComposerPrimaryMode.Queue => (Glyph.List, Of("加入队列", "Queue")),
                ChatComposerPrimaryMode.Steer => (Glyph.CornerUpRight, Of("引导当前回复", "Steer")),
                _ => (Glyph.ArrowUp, Of("发送", "Send"))
            };
            if (_bridge.IsInsightCommand)
                (icon, label) = (Glyph.ChartDonut, Of("打开本地洞察，不发送消息", "Open local insights without sending"));
            if (_glyph != icon)
            {
                _glyph = icon;
                _send.Content = _kit.Icon(icon, 18, _kit.OnSolid);
                HintTip.Set(_send, label);
                AutomationProperties.SetName(_send, label);
            }
        }
        finally { _updating = false; }
    }

    private void OnPaste(object? sender, RoutedEventArgs args)
    {
        if (_draft == _bridge.Current.Input.ActiveDraft && !_disposed) ChatBridge.Execute(_model.AddClipboardCommand);
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ChatWindowViewModel.SelectedCustomAssistant))
            Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
    }

    private void AssistantChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (_disposed || _updating || args.Property != ChatCustomAssistantSelector.SelectedItemProperty) return;
        if (_assistant.SelectedItem is not { } selection || !TrySelectAssistant(selection)) Refresh();
    }

    // The host owns the choice of updating one conversation or the default for a new chat.
    private bool TrySelectAssistant(CustomAssistant selection)
    {
        if (_disposed || !_bridge.Settings.HasAssistantPicker || !CanEditCurrentDraft || _bridge.SwitchingSession ||
            _bridge.Current.Data.IsDisposed || !_model.Settings.Model.CustomAssistants.Contains(selection)) return false;
        _model.SelectedCustomAssistant = selection;
        return true;
    }

    private void EditorChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (_disposed || _updating || change.Property != ChatTextEditor.TextProperty && change.Property != ChatTextEditor.LeadingContentProperty) return;
        if (_draft != _bridge.Current.Input.ActiveDraft) { Refresh(); return; }
        if (change.Property == ChatTextEditor.TextProperty) _model.ChatInputAreaText = _editor.Text;
        if (change.Property == ChatTextEditor.LeadingContentProperty) _model.SelectedStrategy = _editor.LeadingContent as Strategy;
        Refresh();
    }

    private void Submit(bool alternate)
    {
        if (_disposed || _updating || IsComposing || _draft != _bridge.Current.Input.ActiveDraft || _editor.Text != _model.ChatInputAreaText) return;
        if (_bridge.IsInsightCommand && _details("command:" + _model.ChatInputAreaText))
        {
            _model.ChatInputAreaText = string.Empty;
            return;
        }
        _bridge.Submit(alternate);
        FocusEditor();
    }

    private void EditorKeyDown(object? sender, KeyEventArgs args)
    {
        if (_disposed || args.Handled || IsComposing) return;
        if (args.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control) &&
            args.Key is >= Key.D0 and <= Key.D9 && _bridge.Settings.HasAssistantPicker)
        {
            var index = args.Key == Key.D0 ? 9 : args.Key - Key.D1;
            if (index < _model.Settings.Model.CustomAssistants.Count)
                args.Handled = TrySelectAssistant(_model.Settings.Model.CustomAssistants[index]);
            return;
        }
        if (args.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control) && args.Key == Key.K && _prompts.IsVisible)
        {
            args.Handled = true;
            ShowPrompts();
            return;
        }
        if (args.Key != Key.Enter) return;
        var mode = _bridge.Settings.EnterMode switch
        {
            EnterChoice.Enter => ChatSendKeyMode.Enter,
            EnterChoice.Modified => ChatSendKeyMode.CtrlEnter,
            _ => _model.Settings.ChatWindow.SendKeyMode
        };
        var alternate = args.KeyModifiers == mode.GetOppositeModeShortcut().Modifiers && _model.CanSendOppositeMode;
        if (!alternate && args.KeyModifiers != mode.GetSendShortcut().Modifiers) return;
        args.Handled = true;
        if (_model.CanSendDraft) Submit(alternate);
    }

    public void Dispose()
    {
        _disposed = true;
        _model.PropertyChanged -= ModelChanged;
        _editor.PropertyChanged -= EditorChanged;
        _editor.PropertyChanged -= FocusChanged;
        _editor.RemoveHandler(KeyDownEvent, EditorKeyDown);
        _editor.RemoveHandler(TextBox.PastingFromClipboardEvent, OnPaste);
        _assistant.PropertyChanged -= AssistantChanged;
        _assistant.ItemsSource = null;
        _attachments.ItemsSource = null;
        _attachments.RemoveCommand = null;
        _rows.SizeChanged -= Reflow;
        _strip.Content = null;
        _strip.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        _attachmentArea.Children.Remove(_strip);
        _draft = null;
    }
}
