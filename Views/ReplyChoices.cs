using Avalonia.Controls;
using Avalonia.Layout;
using Everywhere.Chat;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>The latest reply can be compared without changing the reading path of earlier turns.</summary>
internal sealed class ReplyChoices : StackPanel
{
    private readonly ChatBridge _bridge;
    private readonly Button _previous, _next, _retry;
    private readonly TextBlock _index;
    private ChatBranchSelection? _branch;

    public ReplyChoices(ChatBridge bridge, Kit kit)
    {
        _bridge = bridge;
        Orientation = Orientation.Horizontal;
        _previous = kit.Button(Glyph.ChevronLeft, null, Of("上一版回答", "Previous answer"), () => Go(-1), height: 25, iconSize: 15).Named("Version.Previous");
        _next = kit.Button(Glyph.ChevronRight, null, Of("下一版回答", "Next answer"), () => Go(1), height: 25, iconSize: 15).Named("Version.Next");
        _index = kit.Text(null, 11.5, kit.Muted).Named("Version");
        _retry = kit.Button(Glyph.Reload, null, Of("重新生成回答", "Regenerate reply"), Retry, height: 26, iconSize: 15).Named("Retry");
        Children.AddRange([_previous, _index, _next, _retry]);
    }

    public void Clear()
    {
        _branch = null;
        IsVisible = false;
    }

    public void Update(ChatTurn turn, TurnContent content)
    {
        var s = _bridge.Settings;
        var chat = _bridge.Current;
        if ((!s.HasRetry && !s.HasVersions) || content.IsIncomplete || content.IsBusy || chat.IsBusy ||
            chat.Data.SelectedTurns.LastOrDefault() != turn || _bridge.NeedsFull || chat.PendingInputs.WaitingCount != 0 ||
            turn.SelectedNodes.FirstOrDefault(n => n.IsMessageLoaded && n.Message is AssistantChatMessage { IsHidden: false }) is not { } node)
        {
            Clear();
            return;
        }
        if (_branch?.Node != node) _branch = new ChatBranchSelection(chat, node);
        else _branch.Refresh();
        var i = _branch.ChoiceIndex;
        var count = _branch.ChoiceCount;
        var versions = s.HasVersions && i >= 0 && count > 1;
        _previous.IsVisible = _index.IsVisible = _next.IsVisible = versions;
        if (versions)
        {
            _index.Text = $"{i + 1} / {count}";
            _previous.IsEnabled = i > 0;
            _next.IsEnabled = i < count - 1;
        }
        // A Framelet vision handoff is not equivalent to native text retry. Never substitute
        // a path for a direct image input or replay an earlier, possibly tool-using turn.
        _retry.IsVisible = s.HasRetry && !content.HasTools && content.Images.Count == 0 &&
            content.Attachments.All(a => a is TextSelectionAttachment) &&
            turn.UserNode is { IsMessageLoaded: true, Message: UserChatMessage { IsHidden: false } } &&
            _bridge.Model.RetryMessageNodeCommand.CanExecute(node);
        IsVisible = versions || _retry.IsVisible;
    }

    private bool IsCurrent(ChatBranchSelection branch) => !_bridge.Current.IsBusy && !_bridge.NeedsFull &&
        !_bridge.Manager.CaptureNavigationSnapshot().WasSwitching && _bridge.Current.PendingInputs.WaitingCount == 0 &&
        _bridge.Current.Data.SelectedTurns.LastOrDefault()?.SelectedNodes.Contains(branch.Node) == true;

    private void Retry()
    {
        if (!_retry.IsEffectivelyVisible || !_bridge.Settings.HasRetry || _branch is not { } branch || !IsCurrent(branch)) return;
        ChatBridge.Execute(_bridge.Model.RetryMessageNodeCommand, branch.Node);
    }

    private void Go(int delta)
    {
        if (!_bridge.Settings.HasVersions || _branch is not { } branch || !IsCurrent(branch)) return;
        branch.Refresh();
        var next = branch.ChoiceIndex + delta;
        if (branch.ChoiceIndex >= 0 && next >= 0 && next < branch.ChoiceCount) branch.ChoiceIndex = next;
    }
}
