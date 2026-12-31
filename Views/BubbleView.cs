using Avalonia;
using CommunityToolkit.Mvvm.Messaging;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>A single continuous reading surface. Empty chats use just the editor and its attachment strip.</summary>
internal sealed partial class BubbleView : Panel, IDisposable
{
    public Control Header { get; }
    public Control EditorGrip => _composer.Grip;
    public Control ResizeGrip { get; }
    public bool IsComposing => _composer.IsComposing || _requests.IsComposing;
    public bool HasPopup => _menu.IsOpen;
    public PixelRect? MenuBounds => _menu.MenuBounds;
    public event Action? MenuChanged { add => _menu.StateChanged += value; remove => _menu.StateChanged -= value; }
    public bool IsMinimal { get; private set; }
    public event Action? SizeRequested;
    private readonly Kit _kit;
    private readonly ChatBridge _bridge;
    private readonly ChatletSettings _settings;
    private readonly ActionsMenu _menu;
    private readonly Transcript _feed;
    private readonly Composer _composer;
    private readonly ScrollViewer _extensions;
    private readonly IDisposable? _projection;
    private readonly StackPanel _starters = Col(4).Named("EmptyStateFooter");
    private IDisposable? _starterLease;
    private readonly RequestPanel _requests;
    private readonly ConversationTray _tray;
    private readonly TextBlock _title, _noticeText, _statusText;
    private readonly Button _pin, _more, _notice, _insight;
    private readonly Border _toast, _drop;
    private readonly TextBlock _dropText;
    private readonly Signal _signal;
    private readonly SessionButton _session;
    private bool _attachmentDraft;
    private readonly Grid _layout;
    private readonly List<Task> _copies = [];
    private IDisposable? _clearToast;
    private bool _disposed;
    private readonly bool _compact;

    public BubbleView(ChatBridge bridge, Kit kit)
    {
        _kit = kit;
        _bridge = bridge;
        _settings = bridge.Settings;
        _compact = _settings.Density == DensityChoice.Compact;
        _menu = new ActionsMenu(kit);
        _composer = new Composer(bridge, kit, _menu, OpenMenu, Notify, OpenDetails);
        _composer.SizeRequested += Reflow;
        _feed = new Transcript(bridge, kit, Copy, text => _composer.Append(text, true), () => _composer.FocusEditor(true));
        _feed.ExtentChanged += Reflow;
        _signal = new Signal(kit) { IsVisible = false };
        _title = kit.Text(null, _compact ? 13.5 : 14.5, kit.Ink, FontWeight.SemiBold).Named("Topic");
        _title.IsHitTestVisible = false;
        _statusText = kit.Text(null, 11, kit.Accent, FontWeight.Medium);
        var title = Columns("*,Auto", 4, _title, _signal);
        var icon = Brand.Mark(_compact ? 23 : 26);
        _insight = kit.Surface(icon, Of("上下文用量", "Context usage"), ShowContext).Named("Usage");
        _insight.Padding = new Thickness(3);
        _insight.CornerRadius = new CornerRadius(9);
        var grip = new Border
        {
            Background = Brushes.Transparent, Child = title, Cursor = new Cursor(StandardCursorType.SizeAll),
            HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(2, 0, 4, 0)
        }.Named("Grip");
        var buttonSize = _compact ? 28 : 32;
        _pin = kit.Button(Glyph.Pin, null, Of("固定展开", "Pin open"), TogglePin, height: buttonSize, iconSize: 16).Named("Pin");
        var expand = kit.Button(Glyph.ArrowsMaximize, null, Of("完整聊天", "Full chat"), () => bridge.Run(Intent.Full),
            height: buttonSize, iconSize: 16).Named("Full");
        _more = kit.Button(Glyph.Dots, null, Of("更多选项", "More options"), ShowMenu, height: buttonSize, iconSize: 18).Named("More");
        _session = new SessionButton(bridge, kit, buttonSize - 3);
        var hide = SessionButton.Hide(bridge, kit, buttonSize);
        foreach (var action in new[] { _pin, expand, _more, hide })
        {
            action.CornerRadius = new CornerRadius(buttonSize / 2d);
            if (action.Content is StackPanel panel && panel.Children[0] is Tabler.Avalonia.TablerIcon symbol) symbol.Foreground = kit.Muted;
        }
        var actions = Row(_compact ? 1 : 2, _session.Control, _pin, _more, expand, hide);
        actions.VerticalAlignment = VerticalAlignment.Center;
        var row = Columns("Auto,*,Auto", 4, _insight, grip, actions);
        var ridge = new Border
        {
            IsHitTestVisible = false, Height = 3, Width = 30, CornerRadius = new CornerRadius(2),
            Background = kit.Muted, Opacity = .22, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center
        };
        Header = new Panel
        {
            Height = _compact ? 39 : 46, Margin = new Thickness(_compact ? 8 : 11, 4, _compact ? 7 : 10, 0),
            Background = Brushes.Transparent, Children = { row, ridge }
        }.Named("Header");
        _noticeText = kit.Text(null, 12.5, kit.Accent, FontWeight.Medium);
        _notice = kit.Surface(Columns("Auto,*,Auto", 6, kit.Icon(Glyph.MessageCircle, 16, kit.Accent), _noticeText,
            kit.Icon(Glyph.ChevronRight, 15, kit.Accent)), Of("打开完整聊天", "Open full chat"), () => bridge.Run(Intent.Full), Tone.Accent).Named("Notice");
        _notice.IsVisible = false;
        _notice.Margin = new Thickness(9, 4, 9, 0);
        _notice.Padding = new Thickness(9, 7);
        _toast = new Border
        {
            Background = kit.Ink, CornerRadius = new CornerRadius(15), Padding = new Thickness(13, 6),
            IsHitTestVisible = false, IsVisible = false, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(10), Child = _statusText
        };
        _statusText.Foreground = kit.Paper;
        _requests = new RequestPanel(bridge, kit);
        _requests.SizeChanged += RequestSizeChanged;
        _tray = new ConversationTray(bridge, kit, Reflow, () => _composer.FocusEditor(true));
        _tray.SizeChanged += RequestSizeChanged;
        var above = Col(0).Named("ComposerAbove");
        // A live refresh replaces the children of one host zone. Separate targets preserve
        // leading-before-trailing order when only the leading toolset changes.
        var leading = new WrapPanel { ItemSpacing = 3, LineSpacing = 3 }.Named("ComposerLeading");
        var trailing = new WrapPanel { ItemSpacing = 3, LineSpacing = 3 }.Named("ComposerTrailing");
        var projectedActions = new WrapPanel
        {
            ItemSpacing = 3, LineSpacing = 3, Children = { leading, trailing }
        }.Named("ComposerActions");
        _extensions = Scroll(Col(0, _starters, above, projectedActions));
        _extensions.MaxHeight = 82;
        _extensions.Margin = new Thickness(9, 0);
        _extensions.SizeChanged += RequestSizeChanged;
        if (_settings.ShowProjectedTools) _projection = bridge.Extensions?.ProjectComposer(above, leading, trailing);
        _layout = Rows("Auto,*,Auto,Auto,Auto,Auto,Auto", 0, Header, _feed, _notice, _tray, _requests, _extensions, _composer);
        ResizeGrip = new Border
        {
            Width = 16, Height = 16, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.BottomRightCorner),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 1),
            Child = kit.Icon(Glyph.GripVertical, 11, kit.Muted), Opacity = .04
        }.Named("Resize");
        ResizeGrip.PointerEntered += (_, _) => ResizeGrip.Opacity = .9;
        ResizeGrip.PointerExited += (_, _) => ResizeGrip.Opacity = .04;
        kit.Motion.Fade(ResizeGrip);
        _dropText = kit.Text(null, 14, kit.Accent, FontWeight.SemiBold);
        _dropText.HorizontalAlignment = HorizontalAlignment.Center;
        _drop = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(5), IsVisible = false, IsHitTestVisible = false,
            Background = kit.Glass, BorderBrush = kit.Solid, BorderThickness = new Thickness(1.5), Child = _dropText };
        Children.AddRange([_layout, ResizeGrip, _toast, _drop]);
        BindInsights();
        Refresh();
    }

    private void RequestSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        FitDraft();
        Reflow();
    }

    private void FitDraft()
    {
        var header = IsMinimal ? 0 : Header.Height + Header.Margin.Top;
        var pending = (_tray.IsVisible ? _tray.DesiredSize.Height : 0) + (_notice.IsVisible ? 38 : 0);
        _composer.FitDraft(_settings.BubbleHeight - header - pending - _extensions.DesiredSize.Height);
    }

    private void Reflow() => SizeRequested?.Invoke();

    public double PreferredHeight(double limit)
    {
        if (_details is not null) return limit;
        var composer = _requests.IsVisible ? Math.Max(118, _requests.DesiredSize.Height) : Math.Max(IsMinimal ? 46 : 69, _composer.DesiredSize.Height);
        composer += _extensions.DesiredSize.Height;
        if (IsMinimal) return Math.Min(limit, composer + 2);
        var fixedHeight = Header.DesiredSize.Height + _notice.DesiredSize.Height + _tray.DesiredSize.Height + composer + 4;
        if (!_settings.IsAutoHeight) return limit;
        if (_attachmentDraft) return Math.Min(limit, fixedHeight);
        return Math.Min(limit, Math.Max(_compact ? 205 : 234, fixedHeight + Math.Max(78, _feed.DocumentHeight)));
    }

    public void Refresh()
    {
        if (_disposed) return;
        var current = _bridge.Current;
        if (_details is not null && (_insightChat != current.Data.Metadata.Id || _bridge.HasRequest)) CloseDetails(false);
        var pending = current.PendingInputs.WaitingCount;
        var draftOnly = _settings.IsAutoHeight && !_bridge.NeedsFull && !current.Data.HasHistory && !current.IsBusy && !_bridge.HasRequest && pending == 0 && (!_settings.ShowTaskList || current.UserInterfaceBroker.TodoItems.Count == 0);
        var minimal = draftOnly && current.Input.ActiveDraft.AttachmentsSource.Count == 0;
        var hadAttachments = _attachmentDraft;
        _attachmentDraft = draftOnly && !minimal;
        var changed = minimal != IsMinimal || hadAttachments != _attachmentDraft;
        IsMinimal = minimal;
        Header.IsVisible = !minimal;
        _feed.IsVisible = !draftOnly;
        _session.Refresh();
        _composer.Margin = minimal ? new Thickness(1, 1) : new Thickness(_compact ? 8 : 11, 5, _compact ? 8 : 11, _compact ? 8 : 11);
        _composer.ApplyLayout(minimal);
        _composer.Refresh();
        var hadRequest = _requests.IsVisible;
        _requests.Refresh();
        _tray.Refresh();
        _composer.IsVisible = !_requests.IsVisible;
        _extensions.IsVisible = _projection is not null && !_requests.IsVisible && !_bridge.NeedsFull;
        // Keep the auto-sized one-line launcher compact. Only a blank fixed-size bubble
        // has space for starter actions, which cease to apply as soon as editing starts.
        var showStarters = _extensions.IsVisible && !_settings.IsAutoHeight && !current.Data.HasHistory &&
            !current.IsBusy && pending == 0 && !current.Input.HasContent && !_bridge.SwitchingSession;
        if (showStarters && _starterLease is null && _bridge.Extensions is { EmptyState: not null } api)
            _starterLease = api.ProjectStarters(_starters, _settings.HasFrameletTools);
        else if (!showStarters && _starterLease is not null)
        {
            _starterLease.Dispose();
            _starterLease = null;
        }
        if (hadRequest != _requests.IsVisible)
        {
            if (hadRequest && _settings.ShouldFocusInput) Dispatcher.UIThread.Post(FocusEditor, DispatcherPriority.Loaded);
            Reflow();
        }
        _feed.Reconcile();
        _title.Text = _bridge.Topic;
        _signal.IsVisible = current.IsBusy || _bridge.HasRequest;
        _signal.Update(current.IsBusy, _bridge.HasRequest, _settings.HasActivityMotion);
        _pin.IsVisible = !minimal;
        _kit.SetTone(_pin, _settings.IsPinned ? Tone.Accent : Tone.Plain);
        var pinTip = _settings.IsPinned ? Of("取消固定", "Unpin") : Of("固定展开", "Pin open");
        HintTip.Set(_pin, pinTip);
        AutomationProperties.SetName(_pin, pinTip);
        var usage = current.ContextUsage.Snapshot;
        var insightTip = _settings.HasContextMeter ? Of("上下文 ", "Context ") + TurnContent.Usage(usage) +
            (_bridge.HasInsights ? Of(" · 打开上下文洞察", " · Open Context Insight") : Of(" · 查看用量", " · View usage")) : Title;
        _insight.IsHitTestVisible = _insight.Focusable = _settings.HasContextMeter;
        HintTip.Set(_insight, insightTip);
        AutomationProperties.SetName(_insight, insightTip);
        _notice.IsVisible = !_requests.IsVisible && _bridge.NeedsFull;
        _noticeText.Text = _bridge.HasRequest ? Of("需要你确认 · 打开完整聊天", "Needs your input · Open full chat") :
            current.Input.Edit is not null ? Of("正在编辑消息 · 打开完整聊天", "Editing a message · Open full chat") :
            current.Data.Metadata.IsArchived ? Of("已归档 · 在完整聊天中查看", "Archived · View in full chat") :
            Of("前往完整聊天继续", "Continue in full chat");
        _composer.IsEnabled = !_bridge.NeedsFull && !_bridge.SwitchingSession;
        ResizeGrip.IsVisible = _details is null && !_settings.IsLocked && !minimal;
        FitDraft();
        if (changed) Reflow();
    }

    public void SaveCursor() { _requests.Save(); _composer.SaveCursor(); }
    public void RestoreCursor() => _composer.RestoreCursor();
    public void FocusEditor() => _composer.FocusEditor();
    public Action? CaptureHistoryFocus(Window owner) => _composer.CaptureHistoryFocus(owner);
    public void CloseMenu() => _menu.Hide();
    public void ShowMenu() => ShowMenu(false);
    public void ShowMenu(bool keyboard) => OpenMenu(IsMinimal ? _composer.MenuAnchor : _more, keyboard);
    public bool CollapseTray() => _tray.Collapse();
    public void GoToEnd() => _feed.Jump();

    private void TogglePin()
    {
        _settings.IsPinned = !_settings.IsPinned;
        Refresh();
        Notify(_settings.IsPinned ? Of("已固定展开", "Pinned open") : Of("已取消固定", "Unpinned"));
    }

    private void ShowContext()
    {
        if (_bridge.HasInsights) { if (!OpenDetails()) _bridge.Run(Intent.Insights); return; }
        var usage = _bridge.Current.ContextUsage.Snapshot;
        Notify(usage.HasUsage ? Of("上下文 ", "Context ") + TurnContent.Usage(usage) +
            (usage.HasUsageRatio ? $"  ·  {usage.TotalTokenCount:N0} / {usage.ContextLimit:N0}" : "") : Of("尚无用量数据", "No usage reported yet"));
    }

    private void OpenMenu(Button anchor) => OpenMenu(anchor, false);

    private void OpenMenu(Button anchor, bool keyboard)
    {
        _menu.Show(anchor, rows =>
        {
            var key = OperatingSystem.IsMacOS() ? "⌘" : "Ctrl+";
            rows.Add(Glyph.Plus, Of("新建对话", "New chat"), () => _bridge.Run(Intent.New), "New", key + "N");
            rows.Add(Glyph.History, Of("会话历史", "History"), () => _bridge.Run(Intent.History), "History", key + "H");
            rows.Break();
            _composer.AddModelActions(rows, anchor);
            if (_settings.HasContextMeter)
                rows.Add(Glyph.ChartDonut, _bridge.HasInsights ? Of("上下文洞察", "Context Insight") : Of("上下文用量", "Context usage"),
                    ShowContext, "Usage", TurnContent.Usage(_bridge.Current.ContextUsage.Snapshot));
            rows.Break();
            rows.Toggles((Glyph.Pin, Of("固定展开", "Pin open"), "Pin", _settings.IsPinned, TogglePin),
                (Glyph.LayersIntersect, Of("置顶", "On top"), "AlwaysOnTop", _settings.IsAlwaysOnTop, () => _settings.IsAlwaysOnTop = !_settings.IsAlwaysOnTop),
                (Glyph.Lock, Of("锁定位置", "Lock"), "Lock", _settings.IsLocked, () => _settings.IsLocked = !_settings.IsLocked));
            rows.Add(Glyph.Focus2, Of("移回屏幕中央", "Center on screen"), () => _bridge.Run(Intent.Reset), "Reset");
            rows.Add(Glyph.Minus, Of("收为胶囊", "Fold to capsule"), () => _bridge.Run(Intent.Fold), "Fold",
                _settings.OnEscape == EscapeChoice.Fold ? "Esc" : null);
            rows.Break();
            rows.Add(Glyph.AdjustmentsHorizontal, Of("浮语设置", "Chatlet settings"), () => _bridge.Run(Intent.Settings), "Settings");
        }, width: 260, keyboard: keyboard);
    }

    public bool CanAcceptInput => _details is null && _composer.IsVisible;
    public void Insert(string text) => _composer.Insert(text);
    public void Message(string text) => Notify(text);
    public void DropHint(string? text)
    {
        _dropText.Text = text;
        _drop.IsVisible = text is not null;
    }

    private void Notify(string message)
    {
        if (_disposed) return;
        _clearToast?.Dispose();
        _statusText.Text = message;
        _toast.IsVisible = true;
        _kit.Motion.Enter(_toast, 3, scale: .975, duration: 144);
        _clearToast = DispatcherTimer.RunOnce(() =>
        {
            _clearToast = null;
            if (!_disposed) _kit.Motion.Exit(_toast, () => _toast.IsVisible = false);
        }, TimeSpan.FromMilliseconds(1500));
    }

    private void Copy(string text)
    {
        if (_disposed || string.IsNullOrWhiteSpace(text)) return;
        _copies.RemoveAll(x => x.IsCompleted);
        _copies.Add(CopyAsync(text));
    }

    private async Task CopyAsync(string text)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) { Notify(Of("剪贴板不可用", "Clipboard unavailable")); return; }
            await clipboard.SetTextAsync(text);
            Notify(Of("已复制回答", "Reply copied"));
        }
        catch (Exception error) when (error is not OutOfMemoryException) { Notify(Of("复制失败", "Couldn’t copy")); }
    }

    public Task Completion => Task.WhenAll(_copies);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _clearToast?.Dispose();
        CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger.Default.UnregisterAll(this);
        ReleaseInsights();
        _menu.Dispose();
        _signal.Pause();
        _feed.ExtentChanged -= Reflow;
        _feed.Dispose();
        _requests.SizeChanged -= RequestSizeChanged;
        _requests.Dispose();
        _tray.SizeChanged -= RequestSizeChanged;
        _tray.Dispose();
        _extensions.SizeChanged -= RequestSizeChanged;
        _starterLease?.Dispose();
        _starterLease = null;
        _projection?.Dispose();
        _extensions.Content = null;
        _composer.SizeRequested -= Reflow;
        _composer.Dispose();
    }
}
