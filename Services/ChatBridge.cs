using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Posyra.Chatlet.Views;
using Everywhere.Messages;
using Everywhere.ViewModels;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Services;

internal enum Intent { Full, Fold, AutoFold, Expand, Hide, History, Insights, Settings, Screenshot, Pick, File, Image, New, SwitchSession, Framelet, Reset }

/// <summary>Thin command boundary. The host owns navigation, approval, message admission, edits, attachments and model selection.</summary>
internal sealed class ChatBridge(ChatWindow host, ChatletSettings settings, Func<string, bool> isAvailable, Action<Intent> run)
{
    public const string InsightsId = "posyra.context-insight";
    public const string FrameletId = "posyra.framelet";
    public IChatExtensions? Extensions { get; init; }
    public Everywhere.Interop.IOverlayInputWatcher? InputWatcher { get; init; }
    public Func<bool?> PointerPressed { get; init; } = static () => null;
    public bool IsPicking { get; set; }
    private WeakReference<VisualElementAttachment>? _lastSelection;
    public void FinishSelection(VisualElementAttachment value) => _lastSelection = new(value);
    public bool IsReviewed(VisualElementAttachment value) => _lastSelection?.TryGetTarget(out var item) == true && item == value;
    public DraftCursor Bookmark { get; } = new();
    public ChatTextEditor? FullEditor => host.FindControl<ChatInputArea>("ChatInputArea")?.GetVisualDescendants().OfType<ChatTextEditor>().FirstOrDefault();
    public ChatWindow Host => host;
    public ChatletSettings Settings => settings;
    public ChatWindowViewModel Model => host.ViewModel;
    public IChatContextManager Manager => Model.ChatContextManager;
    public RootChatContext Current => Manager.Current;
    public bool HasFramelet => isAvailable(FrameletId);
    public bool HasInsights => isAvailable(InsightsId);
    public QuestionBookmarks Questions { get; } = new();
    public ChatPluginUserInterfaceItem? InlineRequest => settings.UseInlineRequests &&
        Current.UserInterfaceBroker.ChatPluginUserInterfaceItems.FirstOrDefault() is ChatPluginUserInterfaceItem item &&
        item is ChatPluginUserInterfaceAskQuestionItem or ChatPluginUserInterfaceConsentRequestItem ? item : null;
    public bool SwitchingSession { get; set; }
    public bool CanSwitchSession => !SwitchingSession && !IsPicking && !NeedsFull && !HasRequest && !Current.IsBusy &&
        Current.PendingInputs.WaitingCount == 0 && !Manager.CaptureNavigationSnapshot().WasSwitching &&
        !Model.PersistChatCommand.IsRunning && !Model.SetTemporaryChatCommand.IsRunning;
    public bool HasRequest => Current.UserInterfaceBroker.ChatPluginUserInterfaceItems.Count > 0;
    public bool NeedsFull => Model.EditingMessageNode is not null || Current.Input.Edit is not null || Model.TextSearch.IsOpen ||
        Current.Data.Metadata.IsArchived || Model.AddFileCommand.IsRunning || Current.Data.IsDisposed || HasRequest && InlineRequest is null;
    public string Topic => settings.ShowTopic && !string.IsNullOrWhiteSpace(Current.Data.Metadata.Topic) ? Current.Data.Metadata.Topic :
        Current.Data.Metadata.IsTemporary ? Of("临时对话", "Temporary chat") : Title;
    public string Status => HasRequest ? Of("等你确认", "Needs you") : Current.IsBusy ? Of("正在回复", "Responding") :
        Current.Input.HasContent ? Of("有草稿", "Draft ready") : Current.Data.HasHistory ? Of("继续对话", "Resume chat") : Of("开始对话", "Start a chat");

    public void Run(Intent intent) => run(intent);

    public bool TryAppend(string message, bool quote = false)
    {
        if (Current.Input.Edit is not null || Current.Data.IsDisposed || Manager.CaptureNavigationSnapshot().WasSwitching) return false;
        if (FollowUp.Append(Model.ChatInputAreaText, message, quote) is not { } result) return false;
        Model.ChatInputAreaText = result;
        return true;
    }

    public static bool Execute(ICommand? command, object? value = null)
    {
        if (command?.CanExecute(value) != true) return false;
        command.Execute(value);
        return true;
    }

    // The companion only leases the host command for these exact forms. If the lease has not
    // settled yet, make the draft visible in full chat for review instead of guessing its owner.
    public bool IsInsightCommand => Model.ChatInputAreaText is "/context" or "/context overview" or "/context timeline" or
        "/context browse" or "/context activity" or "/context agents" or "/context health" && HasInsights;

    public void Submit(bool alternate = false)
    {
        if (InlineRequest is not null) return;
        if (SwitchingSession || NeedsFull || Manager.CaptureNavigationSnapshot().WasSwitching) return;
        // An installed local handler must take precedence over either send gesture.
        var native = host.FindControl<ChatInputArea>("ChatInputArea");
        if (native?.Command is { } command && !ReferenceEquals(command, Model.SendMessageCommand))
        {
            if (native.Text == Model.ChatInputAreaText) Execute(command, native.Text);
            Run(Intent.Full);
            return;
        }
        if (IsInsightCommand) { Run(Intent.Full); return; }
        if (alternate)
        {
            Execute(Model.SendMessageOppositeModeCommand, Model.ChatInputAreaText);
            return;
        }
        Execute(Model.PrimaryComposerActionCommand);
    }

    public bool OpenSubagent(Guid agentId)
    {
        var root = Current;
        if (agentId == Guid.Empty || !root.HasSubagents || root.Data.IsDisposed || Manager.CaptureNavigationSnapshot().WasSwitching) return false;
        // OpenSubagent silently ignores a missing child and can leave a previous tab open.
        // Confirm the host actually selected this child before dismissing the bubble.
        Host.OpenSubagent(agentId);
        if (root != Current || Host.RightSidebar is not { IsOpened: true, ActiveTabId: "everywhere.tab.subagents" } ||
            Host.FindControl<Border>("RightSidebarContentHost")?.Child is not ChatSubagentSidebar sidebar || sidebar.ChatContext != root ||
            sidebar.FindControl<Control>("Detail") is not { IsVisible: true, DataContext: NestedChatContext child } ||
            child.Root != root || child.Data.IsDisposed || child.Data.Metadata.Id != agentId) return false;
        Run(Intent.Full);
        return Host.IsVisible && root == Current;
    }

    public bool OpenInsights()
    {
        if (!HasInsights) return false;
        if (Extensions?.ActivateInsights() == true) return true;
        // ActivateTab cannot recreate a tab closed by the user. Let its owner reopen it
        // without depending on a pinned button, visual tree, toolbar order or host width.
        var opened = false;
        WeakReferenceMessenger.Default.Send(Tuple.Create(host, new Action(() => opened = true)), "posyra.context-insight/open/v1");
        return opened;
    }

    public static void Navigate(string route) => WeakReferenceMessenger.Default.Send<ApplicationMessage>(
        new ShowWindowMessage(ShowWindowMessage.MainWindow, route));
}
