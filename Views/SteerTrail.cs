using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Views;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>Pending steers have no turn of their own. Keep them after the last reply, even on an empty branch.</summary>
internal sealed class SteerTrail(ChatBridge bridge, Kit kit, Action edit) : StackPanel
{
    private readonly Dictionary<ChatPendingInputItem, Entry> _views = [];
    private sealed record Entry(Control View, bool Paused, bool CanEdit);

    public void Clear()
    {
        _views.Clear();
        Children.Clear();
    }

    public void Refresh(RootChatContext chat, IReadOnlyList<PendingSteerPresentationRow> rows, IEnumerable<TurnView> visibleTurns)
    {
        // The primary window may be reading an older range. Never move its viewport just to
        // obtain the tail. Fall back to the queue when its projected segment is not mounted.
        var waiting = chat.PendingInputs.WaitingItems;
        if (rows.Count == 0 && waiting.Count == 0)
        {
            if (_views.Count != 0) Clear();
            return;
        }
        var keep = new HashSet<ChatPendingInputItem>();
        var index = 0;
        foreach (var row in rows) Add(row.Item, row.IsPending && waiting.Contains(row.Item));
        foreach (var item in waiting) Add(item, true);
        foreach (var item in _views.Keys.Where(item => !keep.Contains(item)).ToArray())
            if (_views.Remove(item, out var old)) Children.Remove(old.View);

        void Add(ChatPendingInputItem item, bool canEdit)
        {
            if (!item.IsSteer || item.Message.IsHidden || keep.Contains(item)) return;
            // The graph and the host's published rows can advance on separate dispatcher ticks.
            // Transfer only after a turn in this viewport is displaying this very message.
            if (item.Message.Owner is not null && visibleTurns.Any(turn => turn.ShowsSteer(item.Message))) return;
            keep.Add(item);
            canEdit &= !bridge.HasRequest && !bridge.NeedsFull;
            if (!_views.TryGetValue(item, out var entry) || entry.Paused != item.IsPaused || entry.CanEdit != canEdit)
            {
                if (entry is not null) Children.Remove(entry.View);
                var label = item.IsPaused ? Of("已暂停", "Paused") : Of("等待引导", "Waiting to steer");
                var view = Message(bridge, kit, item.Message, label).Named("Steer.Pending");
                if (canEdit) view.Children.Add(Actions(chat, item));
                _views[item] = entry = new(view, item.IsPaused, canEdit);
            }
            if (index >= Children.Count || Children[index] != entry.View)
            {
                Children.Remove(entry.View);
                Children.Insert(index, entry.View);
            }
            index++;
        }
    }

    private Control Actions(RootChatContext chat, ChatPendingInputItem item)
    {
        bool Current() => this.IsAttachedToVisualTree() && IsEffectivelyVisible && bridge.Current == chat && !bridge.HasRequest && !bridge.NeedsFull &&
            !bridge.Manager.CaptureNavigationSnapshot().WasSwitching && item.IsSteer && chat.PendingInputs.WaitingItems.Contains(item);
        var queue = kit.Button(Glyph.ListNumbers, Of("改回排队", "Queue"), Of("等当前回复结束后再发送", "Send after the current reply"), () =>
        {
            if (Current()) ChatBridge.Execute(bridge.Model.QueuePendingInputCommand, item);
        }, Tone.Soft, 24, 13).Named("Steer.Queue");
        var withdraw = kit.Button(Glyph.Edit, null, Of("撤回到当前草稿", "Move back to draft"), () =>
        {
            if (Current() && ChatBridge.Execute(bridge.Model.WithdrawPendingInputCommand, item)) edit();
        }, height: 25, iconSize: 14).Named("Steer.Edit");
        var remove = kit.Button(Glyph.X, null, Of("移除这条引导", "Remove this steer"), () =>
        {
            if (Current()) ChatBridge.Execute(bridge.Model.RemovePendingInputCommand, item);
        }, height: 25, iconSize: 14).Named("Steer.Remove");
        var actions = Row(3, queue, withdraw, remove);
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        return actions;
    }

    public static StackPanel Message(ChatBridge bridge, Kit kit, UserChatMessage message, string label)
    {
        var status = Row(4, kit.Icon(Glyph.CornerDownRight, 13, kit.Accent), kit.Text(label, 11.5, kit.Accent, FontWeight.Medium));
        status.HorizontalAlignment = HorizontalAlignment.Right;
        var view = Col(4, status);
        if (bridge.Settings.ShowUserText)
        {
            var question = new Border();
            var text = message.Content.Trim();
            if (text.Length == 0 && message is UserStrategyChatMessage strategy) text = strategy.Strategy.NameKey.ToString() ?? "";
            TurnView.FillQuestion(question, bridge.Settings, kit, text, message.Attachments);
            view.Children.Add(question);
        }
        return view;
    }
}
