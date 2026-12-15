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
    public bool IsMinimal { get; private set; }
    public event Action? SizeRequested;
    private readonly Kit _kit;
    private readonly ChatBridge _bridge;
    private readonly ChatletSettings _settings;
    private readonly ActionsMenu _menu;
    private readonly Transcript _feed;
    private readonly Composer _composer;
    private readonly RequestPanel _requests;
    private readonly TextBlock _title, _noticeText, _statusText;
    private readonly Button _pin, _more, _notice, _insight;
    private readonly Border _toast, _drop;
    private readonly TextBlock _dropText;
    private readonly Signal _signal;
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
        _feed = new Transcript(bridge, kit, Copy, text => _composer.Append(text, true));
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
        foreach (var action in new[] { _pin, expand, _more })
        {
            action.CornerRadius = new CornerRadius(buttonSize / 2d);
            if (action.Content is StackPanel panel && panel.Children[0] is Tabler.Avalonia.TablerIcon symbol) symbol.Foreground = kit.Muted;
        }
        var actions = Row(_compact ? 1 : 3, _pin, expand, _more);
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
        _layout = Rows("Auto,*,Auto,Auto,Auto", 0, Header, _feed, _notice, _requests, _composer);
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

    private void RequestSizeChanged(object? sender, SizeChangedEventArgs e) => Reflow();

    private void Reflow() => SizeRequested?.Invoke();

    public double PreferredHeight(double limit)
    {
        if (_details is not null) return limit;
        var composer = _requests.IsVisible ? Math.Max(118, _requests.DesiredSize.Height) : Math.Max(IsMinimal ? 46 : 69, _composer.DesiredSize.Height);
        if (IsMinimal) return Math.Min(limit, composer + 2);
        var fixedHeight = Header.DesiredSize.Height + _notice.DesiredSize.Height + composer + 4;
        if (!_settings.IsAutoHeight) return limit;
        return Math.Min(limit, Math.Max(_compact ? 205 : 234, fixedHeight + Math.Max(78, _feed.DocumentHeight)));
    }

    public void Refresh()
    {
        if (_disposed) return;
        var current = _bridge.Current;
        if (_details is not null && (_insightChat != current.Data.Metadata.Id || _bridge.HasRequest)) CloseDetails(false);
        var pending = current.PendingInputs.WaitingCount;
        var minimal = _settings.IsAutoHeight && !current.Data.HasHistory && !current.IsBusy && !_bridge.HasRequest && pending == 0;
        var changed = minimal != IsMinimal;
        IsMinimal = minimal;
        Header.IsVisible = _feed.IsVisible = !minimal;
        _composer.Margin = minimal ? new Thickness(1, 1) : new Thickness(_compact ? 8 : 11, 5, _compact ? 8 : 11, _compact ? 8 : 11);
        _composer.ApplyLayout(minimal);
        _composer.Refresh();
        var hadRequest = _requests.IsVisible;
        _requests.Refresh();
        _composer.IsVisible = !_requests.IsVisible;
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
        _notice.IsVisible = !_requests.IsVisible && (_bridge.HasRequest || pending != 0 || current.Input.Edit is not null);
        _noticeText.Text = _bridge.HasRequest ? Of("需要你确认 · 打开完整聊天", "Needs your input · Open full chat") :
            current.Input.Edit is not null ? Of("正在编辑消息", "Editing a message") :
            Of($"{pending} 条待处理 · 查看队列", $"{pending} waiting · View queue");
        ResizeGrip.IsVisible = _details is null && !_settings.IsLocked && !minimal;
        if (changed) Reflow();
    }

    public void SaveCursor() { _requests.Save(); _composer.SaveCursor(); }
    public void RestoreCursor() => _composer.RestoreCursor();
    public void FocusEditor() => _composer.FocusEditor();
    public void CloseMenu() => _menu.Hide();
    public void ShowMenu() => OpenMenu(IsMinimal ? _composer.MenuAnchor : _more);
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

    private void OpenMenu(Button anchor)
    {
        _menu.Show(anchor, rows =>
        {
            if (IsMinimal && _settings.HasAssistantPicker)
            {
                rows.Caption(Of("当前助手", "Current assistant"));
                rows.Content.Children.Add(new AssistantMenu(_bridge.Model.Settings.Model));
                rows.Break();
            }
            rows.Add(Glyph.Plus, Of("新建对话", "New chat"), () => _bridge.Run(Intent.New), "New");
            rows.Add(Glyph.Ghost, Of("新建临时对话", "New temporary chat"), () => _bridge.Run(Intent.Temporary), "Temporary");
            rows.Add(Glyph.History, Of("会话历史", "History"), () => _bridge.Run(Intent.History), "History");
            if (_settings.HasContextMeter)
                rows.Add(Glyph.ChartDonut, _bridge.HasInsights ? Of("上下文洞察", "Context Insight") : Of("上下文用量", "Context usage"),
                    ShowContext, "Usage", TurnContent.Usage(_bridge.Current.ContextUsage.Snapshot));
            rows.Break();
            rows.Add(Glyph.Minus, Of("收为胶囊", "Fold to capsule"), () => _bridge.Run(Intent.Fold), "Fold");
            rows.Add(Glyph.Pin, Of("保持展开", "Pin open"), TogglePin, "Pin", selected: _settings.IsPinned);
            rows.Add(Glyph.LayersIntersect, Of("置于其他窗口上方", "Always on top"), () => _settings.IsAlwaysOnTop = !_settings.IsAlwaysOnTop,
                "AlwaysOnTop", selected: _settings.IsAlwaysOnTop);
            rows.Add(Glyph.Lock, Of("锁定位置", "Lock position"), () => _settings.IsLocked = !_settings.IsLocked, "Lock", selected: _settings.IsLocked);
            rows.Add(Glyph.Focus2, Of("移回屏幕中央", "Center on screen"), () => _bridge.Run(Intent.Reset), "Reset");
            rows.Break();
            rows.Add(Glyph.AdjustmentsHorizontal, Of("浮语设置", "Chatlet settings"), () => _bridge.Run(Intent.Settings), "Settings");
            rows.Add(Glyph.X, Of("隐藏浮语", "Hide Chatlet"), () => _bridge.Run(Intent.Hide), "Hide");
        });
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
        _composer.SizeRequested -= Reflow;
        _composer.Dispose();
    }

    private sealed class AssistantMenu : Border
    {
        public AssistantMenu(Everywhere.Configuration.ModelSettings settings)
        {
            var selector = new Everywhere.Views.ChatCustomAssistantSelector
            {
                ItemsSource = settings.CustomAssistants, SelectedItem = settings.SelectedCustomAssistant, MaxWidth = 210
            };
            selector.PropertyChanged += (_, change) =>
            {
                if (change.Property == Everywhere.Views.ChatCustomAssistantSelector.SelectedItemProperty &&
                    selector.SelectedItem is { } next && settings.CustomAssistants.Contains(next)) settings.SelectedCustomAssistant = next;
            };
            Child = selector;
        }
    }
}
