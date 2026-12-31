using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using LiveMarkdown.Avalonia;
using Microsoft.Extensions.DependencyInjection;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Real launch tiles and tabs share one native strip, one composer and one assistant selection.</summary>
internal static class WorkspaceChecks
{
    private const string Inspector = "posyra.context-insight.inspector";
    private const string InspectorTab = "posyra.context-insight.tab.inspector";
    private const string Framelet = "posyra.framelet.tab.attach";
    private const string Controls = ChatExtensions.SidebarId;
    private const string Agents = "everywhere.tab.subagents";
    private const string Start = "everywhere.tab.new";

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static async Task RunAsync(IModTestContext host, ChatWindow chat, Window shell, string output, Action<bool, string> check)
    {
        var sidebar = chat.RightSidebar;
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = transport.Requests;
        var vm = chat.ViewModel;
        var root = vm.ChatContextManager.CreateChat(true);
        var models = vm.Settings.Model;
        var primary = models.SelectedCustomAssistant!;
        var alternate = BubbleChecks.AddAssistant(vm.Settings, Of("潮汐向导", "Tide guide"));
        models.SelectedCustomAssistant = primary;
        var first = Of("上午 10 点开始涨潮。", "The tide comes in at 10 am.");
        var second = Of("傍晚 6 点退潮。", "Low tide is at 6 pm.");
        await root.DispatchAsync(() =>
        {
            root.Data.StartTurn(new UserChatMessage(Of("去灯塔的路什么时候好走？", "When can we walk to the lighthouse?"), []));
            var answer = new AssistantChatMessage();
            var parent = root.Data.Append(answer);
            var child = SubagentChecks.AddChild(root, parent, Of("潮汐预报", "Tide forecast"));
            SubagentChecks.AddCall(parent, child, Of("上午的潮汐", "Check morning tides"), first);
            SubagentChecks.AddCall(parent, child, Of("傍晚的潮汐", "Check evening tides"), second, true);
            answer.AddSpan(new AssistantChatMessageTextSpan(Of(
                "潮汐预报给出了两个时间点。上午 10 点开始涨潮，傍晚 6 点是低潮。\n\n出发前请再确认步道的开放时段。",
                "The tide starts rising at 10 am and reaches low tide at 6 pm.\n\nCheck the trail opening hours before leaving.")) { FinishedAt = DateTimeOffset.UtcNow });
            answer.FinishedAt = DateTimeOffset.UtcNow;
        });
        await Pump(host, 12);
        vm.SelectedCustomAssistant = alternate;
        await Wait(host, () => root.Data.Metadata.CustomAssistantId == alternate.Id, "the conversation's own assistant");
        var draft = root.Input.ActiveDraft;
        var text = Of("请把步道开放时间也标在路线图上。", "Add the opening hours to the route map.");
        draft.Text = text;
        var branch = root.Data.BranchRevision;
        var clipboard = await chat.Clipboard!.TryGetTextAsync();
        var content = chat.FindControl<Border>("RightSidebarContentHost")!;
        var plus = chat.FindControl<Button>("RightSidebarNewTabButton")!;
        var primaryKey = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        chat.IsWindowPinned = true;
        chat.SizeToContent = SizeToContent.Manual;
        async Task Resize(double width)
        {
            chat.Width = width;
            chat.PlatformImpl!.Resize(new Size(width, 750), WindowResizeReason.User);
            await Pump(host, 25);
        }
        async Task ShowTiles()
        {
            if (!sidebar.IsOpened) sidebar.IsOpened = true;
            await Pump(host, 18);
            if (sidebar.ActiveTabId != Start) Click(chat, plus);
            await Wait(host, () => sidebar.ActiveTabId == Start && Tiles().Length > 0, "the native start page");
            await Pump(host, 9);
        }
        Button[] Tiles() => content.GetVisualDescendants().OfType<Button>().Where(b => b.DataContext is ChatRightSidebarTemplate &&
            b.Classes.Contains("Launcher") && b.IsEffectivelyVisible).ToArray();
        async Task Launch(string template, string tab)
        {
            var tile = Tiles().Single(b => ((ChatRightSidebarTemplate)b.DataContext!).Id == template);
            tile.BringIntoView();
            await Pump(host, 8);
            Click(chat, tile);
            await Wait(host, () => sidebar.ActiveTabId == tab, "launching " + tab);
            await Pump(host, 18);
            check(sidebar.IsOpened && sidebar.Tabs.Count(t => t.Id == tab) == 1 && !sidebar.Tabs.Any(t => t.Id == Start),
                $"the native start page hands off to exactly one {tab} tab");
        }
        await Resize(1120);
        await ShowTiles();
        var launchers = Tiles();
        var ids = launchers.Select(b => ((ChatRightSidebarTemplate)b.DataContext!).Id).ToArray();
        check(new[] { Inspector, Framelet, Controls, Agents }.All(id => ids.Count(value => value == id) == 1) &&
            launchers.All(b => b.Focusable && !string.IsNullOrEmpty(AutomationProperties.GetName(b)) && b.Bounds.Height >= 90),
            "three installed mods and the active branch's native agents each have one keyboard-accessible launcher");
        Save(chat, output, "workspace-tiles", 1.5);
        await Launch(Inspector, InspectorTab);
        var inspector = content.Child;
        await ShowTiles();
        await Launch(Controls, Controls);
        check(Find<Control>(content, "Sidebar") is { IsEffectivelyVisible: true } && chat.IsVisible && !shell.IsVisible,
            "viewing Chatlet controls does not open the bubble or switch the conversation");
        Save(chat, output, "workspace-controls", 1.5);
        await ShowTiles();
        await Launch(Inspector, InspectorTab);
        check(ReferenceEquals(content.Child, inspector) && inspector is { Name: "ContextInsightDrawer" },
            "returning through the launcher reuses the live inspector and its current page");
        await ShowTiles();
        await Launch(Framelet, Framelet);
        check(content.Child is { Name: "FrameletSidebar" } && transport.Requests == requests &&
            draft.Text == text && draft.Attachments.Count == 0 && await chat.Clipboard!.TryGetTextAsync() == clipboard,
            "switching between the three workspaces never copies, attaches or sends anything");
        Save(chat, output, "workspace-framelet", 1.5);
        await Resize(400);
        await ShowTiles();
        CheckHeader(chat, check);
        Save(chat, output, "workspace-minimum", 2);
        await Launch(Framelet, Framelet);
        await PickColorAsync(host, chat, content, check);
        check(draft.Text == text && await chat.Clipboard!.TryGetTextAsync() == clipboard && transport.Requests == requests &&
            root.Input.ActiveDraft == draft && vm.SelectedCustomAssistant == alternate && models.SelectedCustomAssistant == primary,
            "a compact sidebar attachment stays local to its draft and preserves both assistant choices");
        await Resize(1120);
        KeyPress(chat, Key.B, primaryKey | KeyModifiers.Shift);
        await Pump(host, 30);
        check(shell.IsVisible && !chat.IsVisible && Find<ChatTextEditor>(shell, "Editor")?.Text == text &&
            shell.GetVisualDescendants().OfType<ModAttachmentContentHost>().Any(c => c.Attachment == draft.Attachments.Single() && c.Child != c.FallbackContent),
            "the bubble inherits a sidebar attachment, rendered by its original owner");
        KeyPress(shell, Key.I, primaryKey | KeyModifiers.Shift);
        await Pump(host, 28);
        var fleet = shell.GetVisualDescendants().OfType<Border>().Single(b => b.Focusable && b.IsEffectivelyVisible &&
            AutomationProperties.GetName(b) is "编队" or "Agents");
        Click(shell, fleet);
        Button? OpenAgent() => shell.GetVisualDescendants().OfType<Button>().SingleOrDefault(b =>
            AutomationProperties.GetAutomationId(b) == "ContextInsight.OpenAgent" && b.IsEffectivelyVisible);
        await Wait(host, () => OpenAgent() is not null, "a single reusable agent in the bubble inspector");
        OpenAgent()!.BringIntoView();
        await Pump(host, 32);
        Save((Control)shell.Content!, output, "workspace-agent-link", 1.5);
        Click(shell, OpenAgent()!);
        await Wait(host, () => chat.IsVisible && !shell.IsVisible && sidebar.ActiveTabId == Agents, "the linked native agent conversation");
        await Pump(host, 32);
        var replies = content.GetVisualDescendants().OfType<MarkdownTextBlock>().Where(b => b.IsEffectivelyVisible).Select(b => b.ActualText).ToArray();
        check(replies.Contains(first) && replies.Contains(second) && root == vm.ChatContextManager.Current &&
            root.Data.BranchRevision == branch && root.Input.ActiveDraft == draft && draft.Text == text && draft.Attachments.Count == 1 &&
            vm.SelectedCustomAssistant == alternate && models.SelectedCustomAssistant == primary && transport.Requests == requests,
            "the bubble's inspector reopens both child turns in the host while preserving the parent branch, draft and assistant");
        Save(chat, output, "workspace-agent", 1.5);
        draft.RemoveAttachment(draft.Attachments.Single());
        foreach (var tab in sidebar.Tabs.Where(t => t.Id != Agents).ToArray()) sidebar.CloseTab(tab.Id);
        await Resize(400);
        check(sidebar.Tabs.Count() == 1 && sidebar.ActiveTabId == Agents, "the native subagent tab can stand alone");
        CheckHeader(chat, check, Agents);
        Save(chat, output, "workspace-agent-minimum", 2);
        await ShowTiles();
        CheckHeader(chat, check);
    }

    private static async Task PickColorAsync(IModTestContext host, ChatWindow chat, Border content, Action<bool, string> check)
    {
        Window? picker = null;
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) =>
        {
            if (w.GetType().Name == "ClipboardPicker") picker = w;
        }, RoutingStrategies.Direct, true);
        var draft = chat.ViewModel.ChatContextManager.Current.Input.ActiveDraft;
        var editor = chat.FindControl<ChatInputArea>("ChatInputArea")!.TextEditor!;
        var field = editor.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
        editor.Focus();
        field.Select(2, 5);
        var history = content.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "FrameletSidebarHistory");
        history.BringIntoView();
        await Pump(host, 8);
        Click(chat, history);
        await Wait(host, () => picker is { IsVisible: true }, "the sidebar's clipboard picker");
        await Pump(host, 14);
        var opened = picker!;
        var row = opened.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b) == "Framelet.HistoryRow.0");
        Click(opened, row);
        await Wait(host, () => draft.Attachments.Count != 0, "the chosen color swatch");
        await Pump(host, 24);
        check(!chat.RightSidebar.IsOpened && !opened.IsVisible && editor.IsKeyboardFocusWithin && field.SelectionStart == 2 &&
            field.SelectionLength == 5 && draft.Attachments is [ModAttachment { TypeId: "posyra.framelet:clipboard", FallbackPrompt: "#146C94" }],
            $"a single choice dismisses the overlay and returns to the selected range ({field.SelectionStart} + {field.SelectionLength})");
    }

    public static void CheckRemaining(ChatWindow chat, string retired, Action<bool, string> check)
    {
        var sidebar = chat.RightSidebar;
        if (retired == "posyra.context-insight")
        {
            check(!sidebar.IsOpened && !sidebar.Tabs.Any() && chat.FindControl<ScrollViewer>("RightSidebarTabsScrollViewer")!.Margin.Left == 0,
                "closing the last launcher restores the native strip and leaves no orphan tabs");
            return;
        }
        var tiles = chat.FindControl<Border>("RightSidebarContentHost")!.GetVisualDescendants().OfType<Button>()
            .Select(b => (b.DataContext as ChatRightSidebarTemplate)?.Id).Where(id => id is not null).ToHashSet();
        check(!tiles.Contains(Controls) && tiles.Contains(Inspector) && (retired == HostChecks.Id
                ? tiles.Contains(Framelet) && tiles.Contains(Agents)
                : !tiles.Contains(Framelet) && !tiles.Contains(Agents)),
            $"retiring {retired} removes only its own launcher and respects the current branch");
        CheckHeader(chat, check);
    }

    private static void CheckHeader(ChatWindow chat, Action<bool, string> check, string expected = Start)
    {
        var history = chat.FindControl<Control>("HistoryButton")!;
        var viewport = chat.FindControl<ScrollViewer>("RightSidebarTabsScrollViewer")!;
        var plus = chat.FindControl<Button>("RightSidebarNewTabButton")!;
        var end = history.TranslatePoint(new Point(history.Bounds.Width, 0), chat)!.Value.X;
        var start = viewport.TranslatePoint(default, chat)!.Value.X;
        var add = plus.TranslatePoint(default, chat)!.Value.X;
        var title = chat.FindControl<Border>("RightSidebarTitleBarBorder")!;
        var origin = Math.Max(end, chat.ClientSize.Width - title.Bounds.Width);
        check(chat.RightSidebar.IsOpened && chat.RightSidebar.ActiveTabId == expected && start > end && start <= origin + 12 &&
            viewport.Bounds.Width >= 64 && start + viewport.Bounds.Width <= add + 1,
            $"compact history, scroll strip and plus share one clearance ({end:0} < {start:0} < {add:0})");
    }
}
