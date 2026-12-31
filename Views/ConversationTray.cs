using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>The queue and checklist belong to the current root. Never resubmit an item to change its mode.</summary>
internal sealed class ConversationTray : Border, IDisposable
{
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly Button _toggle, _resume;
    private readonly TextBlock _label;
    private readonly ScrollViewer _viewport;
    private readonly StackPanel _items = Col(3);
    private readonly Action _changed, _edit;
    private RootChatContext? _chat;
    private bool _expanded, _disposed;
    private (ChatPendingInputItem Item, bool Paused)[] _pending = [];
    private ChatPluginTodoItem[] _tasks = [];

    public ConversationTray(ChatBridge bridge, Kit kit, Action changed, Action edit)
    {
        _bridge = bridge;
        _kit = kit;
        _changed = changed;
        _edit = edit;
        _label = kit.Text(null, 12, kit.Muted, FontWeight.Medium);
        _toggle = kit.Surface(Columns("Auto,*,Auto", 6, kit.Icon(Glyph.ListCheck, 15, kit.Accent), _label,
            kit.Icon(Glyph.ChevronDown, 14, kit.Muted)), Of("展开或收起任务与队列", "Show or hide tasks and queue"), Toggle).Named("Tray");
        _toggle.Padding = new Thickness(6, 3);
        _toggle.MinHeight = 25;
        _resume = kit.Button(Glyph.PlayerPlay, Of("继续", "Resume"), Of("恢复排队的消息", "Resume pending messages"), () =>
        {
            if (Current && bridge.Current.PendingInputs.IsDrainPaused) ChatBridge.Execute(bridge.Model.ResumePendingInputsCommand);
        }, Tone.Accent, 25, 13).Named("Queue.Resume");
        _viewport = Scroll(_items);
        _viewport.IsVisible = false;
        _viewport.MaxHeight = 116;
        Margin = new Thickness(10, 1, 10, 0);
        Child = Col(2, Columns("*,Auto", 3, _toggle, _resume), _viewport);
        IsVisible = false;
    }

    private bool Current => !_disposed && _bridge.Current == _chat && !_bridge.HasRequest && !_bridge.NeedsFull &&
        !_bridge.Manager.CaptureNavigationSnapshot().WasSwitching;

    public void Refresh()
    {
        if (_disposed) return;
        var root = _bridge.Current;
        var changed = _chat != root;
        if (changed)
        {
            _chat = root;
            _expanded = false;
            _viewport.Offset = default;
            _pending = []; _tasks = [];
            _items.Children.Clear();
        }
        var pending = root.PendingInputs.QueuedItems;
        var paused = root.PendingInputs.IsDrainPaused;
        var tasks = root.UserInterfaceBroker.TodoItems;
        var showTodos = _bridge.Settings.ShowTaskList && tasks.Count > 0;
        var visible = !_bridge.HasRequest && (pending.Count != 0 || showTodos || paused);
        changed |= visible != IsVisible;
        IsVisible = visible;
        if (!visible)
        {
            _expanded = false; _viewport.IsVisible = false;
            if (_items.Children.Count > 0) _items.Children.Clear();
            _pending = []; _tasks = [];
            if (changed) _changed();
            return;
        }
        var queueText = pending.Count > 0 ? Of($"{pending.Count} 条排队中", $"{pending.Count} queued") : null;
        var todoText = showTodos ? Of($"任务 {tasks.CompletedCount}/{tasks.Count}", $"Tasks {tasks.CompletedCount}/{tasks.Count}") : null;
        _label.Text = string.Join("  ·  ", new[] { queueText, todoText, paused ? Of("已暂停", "Paused") : null }.Where(x => x is not null));
        _resume.IsVisible = paused;
        _toggle.IsEnabled = pending.Count > 0 || showTodos;
        if (!_toggle.IsEnabled) _expanded = false;
        _viewport.MaxHeight = Math.Clamp(_bridge.Settings.BubbleHeight * .27, 58, 148);
        _viewport.IsVisible = _expanded;
        var tasksChanged = showTodos ? !_tasks.SequenceEqual(tasks) : _tasks.Length != 0;
        if (_expanded && (changed || tasksChanged || !_pending.SequenceEqual(pending.Select(i => (i, i.IsPaused)))))
        {
            _items.Children.Clear();
            _pending = [.. pending.Select(i => (i, i.IsPaused))];
            _tasks = showTodos ? [.. tasks] : [];
            foreach (var item in pending) AddPending(item);
            foreach (var item in _tasks) AddTodo(item);
            changed = true;
        }
        if (changed) _changed();
    }

    public bool Collapse()
    {
        if (!_expanded) return false;
        Toggle();
        return true;
    }
    private void Toggle()
    {
        if (!Current) return;
        _expanded = !_expanded;
        Refresh();
        if (_expanded) _kit.Motion.Enter(_viewport, 3, duration: 142);
        _changed();
    }

    private void AddPending(ChatPendingInputItem item)
    {
        bool StillHere() => Current && item.IsQueue && _bridge.Current.PendingInputs.QueuedItems.Contains(item);
        var model = _bridge.Model;
        var mode = _kit.Button(Glyph.CornerDownRight, Of("立即引导", "Steer now"),
            Of("将这条消息用于当前回复", "Steer the current reply with this message"), () =>
            {
                if (StillHere() && !item.IsPaused) ChatBridge.Execute(model.SteerPendingInputCommand, item);
                Refresh();
            }, Tone.Soft, 24, 12).Named("Queue.Steer");
        mode.IsEnabled = !item.IsPaused;
        mode.Padding = new Thickness(6, 0);
        var title = string.IsNullOrWhiteSpace(item.PreviewText) ? item.StrategyName ?? Of("附件", "Attachment") : item.PreviewText;
        if (item.HasAttachments) title = $"+{item.AttachmentCount}  {title}";
        var label = _kit.Text(title, 12);
        HintTip.Set(label, Transcript.Short(title, 320));
        var edit = _kit.Button(Glyph.Edit, null, Of("撤回到当前草稿", "Move back to draft"), () =>
        {
            if (StillHere() && ChatBridge.Execute(model.WithdrawPendingInputCommand, item)) _edit();
        }, height: 25, iconSize: 14).Named("Queue.Edit");
        var drop = _kit.Button(Glyph.X, null, Of("从队列中移除", "Remove from queue"), () =>
        {
            if (StillHere()) ChatBridge.Execute(model.RemovePendingInputCommand, item);
        }, height: 25, iconSize: 14).Named("Queue.Remove");
        _items.Children.Add(Columns("Auto,*,Auto,Auto", 4, mode, label, edit, drop));
    }

    private void AddTodo(ChatPluginTodoItem todo)
    {
        var (glyph, color) = todo.Status switch
        {
            ChatPluginTodoStatus.Completed => (Glyph.CircleCheck, _kit.Accent),
            ChatPluginTodoStatus.InProgress => (Glyph.CircleDashed, _kit.Sky.Ink),
            _ => (Glyph.Circle, _kit.Muted)
        };
        var text = _kit.Text(todo.Title, 12, todo.Status == ChatPluginTodoStatus.Completed ? _kit.Muted : _kit.Ink, wrap: true);
        if (todo.Status == ChatPluginTodoStatus.Completed) text.TextDecorations = TextDecorations.Strikethrough;
        var detail = _kit.Text(todo.Description, 11.5, _kit.Muted, wrap: true);
        detail.IsVisible = !string.IsNullOrWhiteSpace(todo.Description);
        _items.Children.Add(Columns("Auto,*", 6, _kit.Icon(glyph, 15, color), Col(1, text, detail)).Margin(6, 2));
    }

    public void Dispose()
    {
        _disposed = true;
        _chat = null;
        _pending = [];
        _tasks = [];
        _viewport.Content = null;
        _viewport.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        if (_viewport.Parent is Panel parent) parent.Children.Remove(_viewport);
        _items.Children.Clear();
        Child = null;
    }
}
