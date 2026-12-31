using System.Reflection;
using CommunityToolkit.Mvvm.Messaging;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.Harness;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using LiveMarkdown.Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Services;
using Tabler.Avalonia;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class SubagentChecks
{
    // Build the same graph as the host's storage fixtures, with no agent request or network access.
    // Only the fixture needs the host's internal attachment methods and reference-block type.
    internal static ChatData AddChild(RootChatContext root, ChatMessageNode parent, string title)
    {
        var child = (ChatData)typeof(ChatData).GetMethod("NewSubagent", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [title, parent.Id])!;
        typeof(RootChatContext).GetMethod("AttachSubagent", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(root, [child]);
        return child;
    }

    internal static void AddCall(ChatMessageNode parent, ChatData child, string prompt, string response, bool continuation = false)
    {
        var turn = child.StartTurn(new UserChatMessage(prompt, []));
        var answer = new AssistantChatMessage { FinishedAt = DateTimeOffset.UtcNow };
        answer.AddSpan(new AssistantChatMessageTextSpan(response) { FinishedAt = DateTimeOffset.UtcNow });
        child.Append(answer);
        const string method = "manage_subagent";
        var call = new FunctionCallChatMessage(TablerIconKind.Robot, new DirectLocaleKey(method));
        var id = Guid.NewGuid().ToString();
        call.AddCall(new ToolCallRecord(method, "builtin.essential", id, new Dictionary<string,object?>
        {
            ["action"] = continuation ? "continue" : "spawn", ["title"] = child.Metadata.Topic, ["prompt"] = prompt
        }));
        var block = typeof(ChatPluginDisplayBlock).Assembly.GetType("Everywhere.Chat.Plugins.ChatPluginSubagentReferenceBlock", true)!;
        call.DisplaySink.AppendBlock((ChatPluginDisplayBlock)Activator.CreateInstance(block, child.Metadata.Id, turn.Id)!);
        call.AddResult(new ToolResultRecord(method, "builtin.essential", id, response));
        call.FinishedAt = DateTimeOffset.UtcNow;
        ((AssistantChatMessage)parent.Message).AddSpan(new AssistantChatMessageFunctionCallSpan(call) { FinishedAt = DateTimeOffset.UtcNow });
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = model.Requests;
        var assistant = BubbleChecks.AddAssistant(native.ViewModel.Settings, Of("海岸向导", "Coast guide"));
        var settings = new ChatletSettings { Motion = MotionChoice.Off, BubbleWidth = 380, BubbleHeight = 550 };
        using var windows = new RoutingChecks();
        using var session = new ChatSession(host.Services, settings, id => id == ChatBridge.InsightsId,
            host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Subagents"));
        native.Hide();
        session.Start();
        var bridge = session.Bridge;
        var root = bridge.Manager.CreateChat(true);
        var route = Of("海岸步道", "Coastal trail");
        var tide = Of("潮汐预报", "Tide forecast");
        var reply = Of("中午开始退潮。", "The tide turns at noon.");
        var secondReply = Of("傍晚六点是低潮。", "Low tide at 18:00.");
        var siblingReply = Of("沿海堤走。", "Take the seawall.");
        ChatData tideChat = null!;
        ChatMessageNode parent = null!;
        await root.DispatchAsync(() =>
        {
            root.Data.StartTurn(new UserChatMessage(Of("明天能沿着海堤去灯塔吗？", "Can we walk to the lighthouse tomorrow?"), []));
            parent = root.Data.Append(new AssistantChatMessage { IsBusy = true });
            var routeChat = AddChild(root, parent, route);
            tideChat = AddChild(root, parent, tide);
            AddCall(parent, routeChat, Of("查一下步行路线", "Find a route"), siblingReply);
            AddCall(parent, tideChat, Of("查一下潮汐", "Check tides"), reply);
            AddCall(parent, tideChat, Of("傍晚呢？", "Check the evening"), secondReply, true);
        });
        root.Input.Draft.Text = Of("帮我把路线记下来", "Keep the route for later");
        var draft = root.Input.Draft.Text;
        var childTail = tideChat.SelectedNodes[^1];
        var pinned = native.IsWindowPinned;
        try
        {
            native.IsWindowPinned = true;
            bridge.Run(Intent.Expand);
            await Pump(host, 22);
            var shell = windows.Bubble!;
            foreach (var group in root.Presentation.Rows.OfType<ActivityGroupPresentationRow>().ToArray()) group.IsExpanded = true;
            await Pump(host, 20);
            Button[] Markers() => shell.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.CommandParameter is ChatMetadata).ToArray();
            var links = Markers();
            check(links.Length == 3 && links.Count(b => b.CommandParameter == tideChat.Metadata) == 2,
                $"native spawn and continue links identify the original child, including repeated calls ({links.Length})");
            Save((Control)shell.Content!, output, "subagent-activity", 1.5);
            bool Request(Guid chat, Guid agent)
            {
                var accepted = false;
                WeakReferenceMessenger.Default.Send(Tuple.Create(native, chat, agent, new Action(() => accepted = true)), Companions.OpenSubagent);
                return accepted;
            }
            var id = root.Data.Metadata.Id;
            var agentId = tideChat.Metadata.Id;
            check(!Request(Guid.NewGuid(), agentId) && Request(id, Guid.Empty) && !native.IsVisible && shell.IsVisible,
                "the inline inspector queries the current chat without showing the native window");
            check(!Request(id, Guid.NewGuid()) && !native.IsVisible && shell.IsVisible && Request(id, Guid.Empty),
                "a missing child does not bring an unrelated native view to the front");
            settings.HasInlineInsights = false;
            check(!Request(id, agentId) && !native.IsVisible, "disabling inline insights rejects deferred child navigation");
            settings.HasInlineInsights = true;
            await Pump(host, 10);
            var target = Markers().Last(b => b.CommandParameter == tideChat.Metadata);
            Click(shell, target);
            await Pump(host, 24);
            var sidebar = native.GetVisualDescendants().OfType<ChatSubagentSidebar>().SingleOrDefault();
            check(native.IsVisible && !shell.IsVisible && native.RightSidebar.IsOpened && sidebar?.ChatContext == root,
                "the bubble link opens the real subagent workspace in the original chat window");
            if (sidebar is null) return;
            var visible = sidebar.GetVisualDescendants().OfType<MarkdownTextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.ActualText).ToArray();
            check(visible.Contains(reply) && visible.Contains(secondReply) && !visible.Contains(siblingReply),
                "the sidebar opens the chosen child directly, including its earlier turn and no sibling messages");
            check(root.Input.Draft.Text == draft && bridge.Current == root && root.Data.SelectedNodes[^1] == parent &&
                tideChat.SelectedNodes[^1] == childTail && model.Requests == requests,
                "following a child never changes the selected branch, drafts, or model traffic");
            Save(sidebar, output, "subagent-sidebar", 1.5);
            bridge.Run(Intent.Expand);
            await Pump(host, 16);
            check(native.RightSidebar.ActiveTabId == "everywhere.tab.subagents" && Request(id, Guid.Empty) && !Request(id, Guid.NewGuid()),
                "an already open agent tab cannot acknowledge a different, unavailable child");
            await Pump(host, 16);
            check(!native.IsVisible && shell.IsVisible && root.Input.Draft.Text == draft && model.Requests == requests,
                "stale child navigation leaves the bubble and its draft in place");
            native.RightSidebar.CloseTab("everywhere.tab.subagents");
            check(Request(id, Guid.Empty), "the inspector can query a fresh child entry after switching surfaces");
            var extra = await root.DispatchAsync(() => root.Data.StartTurn(new UserChatMessage("Check the second route", [])));
            await Pump(host, 8);
            check(!Request(id, agentId) && !native.IsVisible && shell.IsVisible,
                "switching the parent path invalidates the inspector's earlier child action");
            check(Request(id, Guid.Empty) && Request(id, agentId), "the current inspector can explicitly open the child");
            await Pump(host, 20);
            check(native.RightSidebar.IsOpened && native.IsVisible && !shell.IsVisible && root.Data.SelectedNodes[^1] == extra &&
                native.GetVisualDescendants().OfType<ChatSubagentSidebar>().SingleOrDefault()?.ChatContext == root,
                "inspector navigation uses the same native tab and preserves the current parent turn");
            native.RightSidebar.CloseTab("everywhere.tab.subagents");
            var next = bridge.Manager.CreateChat(true);
            await Pump(host, 10);
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Pump(host, 8);
            check(bridge.Current == next && !next.Input.HasContent && !native.RightSidebar.IsOpened && model.Requests == requests,
                "a stale activity link cannot reopen a different conversation's child");
        }
        finally
        {
            native.RightSidebar.IsOpened = false;
            native.RightSidebar.CloseTab("everywhere.tab.subagents");
            native.IsWindowPinned = pinned;
            native.Hide();
            native.ViewModel.Settings.Model.CustomAssistants.Remove(assistant);
        }
    }
}
