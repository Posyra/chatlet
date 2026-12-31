using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class QueueChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var calls = model.Requests;
        var s = new ChatletSettings { Motion = MotionChoice.Off };
        var bridge = new ChatBridge(host.Services.GetRequiredService<ChatWindow>(), s, _ => false, _ => { });
        var current = bridge.Manager.CreateChat(true);
        current.Input.Draft.Text = "First";
        var pending = current.PendingInputs.Enqueue(new UserChatMessage("Next", []), ChatInputDeliveryMode.Queue, null);
        var tasks = current.UserInterfaceBroker.TodoItems.SourceList;
        tasks.Add(new ChatPluginTodoItem { Id = 1, Title = "Check times", Status = ChatPluginTodoStatus.Completed });
        tasks.Add(new ChatPluginTodoItem { Id = 2, Title = "Compare routes", Status = ChatPluginTodoStatus.InProgress });
        await Pump(host);
        using var shell = new FloatingChat(bridge);
        using var tracker = new SceneTracker(bridge);
        tracker.Changed += shell.Refresh;
        shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 14);
        Click(shell, Find<Button>(shell,"Tray")!);
        await Pump(host, 8);
        check(shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Compare routes" && t.IsEffectivelyVisible),
            "the expandable composer tray shows the real host checklist");
        Save((Control)shell.Content!, output, "tasks-and-queue", 1.5);
        var oldSteer = Find<Button>(shell, "Queue.Steer")!;
        Click(shell, oldSteer);
        await Pump(host, 12);
        check(pending.IsSteer && current.PendingInputs.WaitingCount == 1 && current.PendingInputs.QueuedItems.Count == 0 &&
            Find<Button>(shell,"Queue.Steer") is null && Find<Button>(shell,"Steer.Queue")?.IsEffectivelyVisible == true,
            "Steer now moves the same queue item into the transcript, even before the first turn");
        oldSteer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(pending.IsSteer && shell.GetVisualDescendants().OfType<TextBlock>().Count(t => t.Text == "Next") == 1,
            "a second click on a retired one-way action cannot put the message back or duplicate it");
        Save((Control)shell.Content!, output, "inline-steer", 1.5);
        Click(shell, Find<Button>(shell,"Steer.Queue")!);
        await Pump(host, 10);
        check(pending.IsQueue && Find<Button>(shell,"Queue.Edit") is not null && Find<Button>(shell,"Steer.Edit") is null,
            "Queue moves the waiting steer back into the tray without resubmitting it");
        current.Cancel();
        await Pump(host, 8);
        var paused = Find<Button>(shell, "Queue.Steer")!;
        paused.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(!paused.IsEnabled && pending.IsQueue && pending.IsPaused && Find<Button>(shell,"Queue.Resume")!.IsEffectivelyVisible,
            "a paused queue cannot be promoted, including by an already dispatched click");
        Click(shell, Find<Button>(shell,"Queue.Edit")!);
        await Pump(host, 8);
        check(current.Input.Draft.Text == "First\nNext" && current.PendingInputs.WaitingCount == 0 && model.Requests == calls,
            "withdrawing a queued item appends to the draft without sending it");
        var attachment = new TextSelectionAttachment("Selection");
        var first = current.PendingInputs.Enqueue(new UserChatMessage("Same", [attachment]), ChatInputDeliveryMode.Steer, null);
        var second = current.PendingInputs.Enqueue(new UserChatMessage("Same", []), ChatInputDeliveryMode.Steer, null);
        await Pump(host, 12);
        check(shell.GetVisualDescendants().OfType<TextBlock>().Count(t => t.Text == "Same") == 2,
            "two identically worded steers remain individually addressable");
        var edit = Find<Button>(shell, "Steer.Edit")!;
        edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 8);
        check(current.Input.Draft.Text == "First\nNext\nSame" && current.Input.Draft.Attachments.Single() == attachment &&
            current.PendingInputs.WaitingItems.Single() == second && !current.PendingInputs.WaitingItems.Contains(first) && model.Requests == calls,
            "withdraw restores precisely the chosen steer and its attachment to the existing draft");
        current.Cancel();
        tasks.Clear();
        await Pump(host, 8);
        check(Find<Button>(shell, "Queue.Resume")!.IsEffectivelyVisible && Find<Button>(shell, "Queue.Steer") is null && second.IsPaused,
            "a paused steer still has a resume action when no ordinary messages are queued");
        Find<Button>(shell,"Steer.Remove")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 8);
        check(current.PendingInputs.WaitingCount == 0 && Find<Control>(shell, "Steer.Pending") is null && model.Requests == calls,
            "removing a pending steer clears the tail without touching the draft");
        tasks.Add(new ChatPluginTodoItem { Id = 2, Title = "Compare routes", Status = ChatPluginTodoStatus.InProgress });
        current.PendingInputs.Enqueue(new UserChatMessage("Other", []), ChatInputDeliveryMode.Queue, null);
        current.PendingInputs.Enqueue(new UserChatMessage("Waiting", []), ChatInputDeliveryMode.Steer, null);
        await Pump(host, 12);
        Click(shell, Find<Button>(shell,"Tray")!);
        await Pump(host, 5);
        KeyPress(shell, Key.Escape);
        check(shell.IsOpen && Find<Button>(shell,"Queue.Steer")?.IsEffectivelyVisible != true,
            "Escape closes task detail before folding");
        var stale = Find<Button>(shell,"Steer.Edit")!;
        var next = bridge.Manager.CreateChat(true);
        await Pump(host);
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(!shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text is "Compare routes" or "Waiting") &&
            !next.Input.HasContent && model.Requests == calls, "changing chats drops the task list and invalidates old steer actions");
        tracker.Changed -= shell.Refresh;
        shell.Dismiss(false);
        await DeliveredAsync(host, bridge, output, check);
        await BusyAsync(host, bridge, model, check);
    }

    private static async Task BusyAsync(IModTestContext host, ChatBridge bridge, OfflineModel transport, Action<bool, string> check)
    {
        var service = host.Services.GetRequiredService<IChatService>();
        var assistant = BubbleChecks.AddAssistant(bridge.Model.Settings, "Coastal guide");
        var root = bridge.Manager.CreateChat(true);
        bridge.Settings.ShowActivities = true;
        using var shell = new FloatingChat(bridge);
        using var tracker = new SceneTracker(bridge);
        tracker.Changed += shell.Refresh;
        shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        var before = transport.Requests;
        var autoTitle = bridge.Model.Settings.ChatWindow.AutomaticallyGenerateTitle;
        var steer = new UserChatMessage("Keep to the shoreline", []);
        try
        {
            bridge.Model.Settings.ChatWindow.AutomaticallyGenerateTitle = false;
            transport.Hold = true;
            await service.SubmitMessageAsync(root, new UserChatMessage("Plan a walk", []), assistant, ChatInputDeliveryMode.Queue);
            await Wait(host, () => transport.Requests == before + 1, "the isolated model is busy", 16000);
            await service.SubmitMessageAsync(root, steer, assistant, ChatInputDeliveryMode.Steer);
            await Wait(host, () => Find<Control>(shell, "Steer.Pending")?.IsEffectivelyVisible == true, "pending steer on live reply");
            check(Find<Button>(shell, "Tray")?.IsEffectivelyVisible != true && root.PendingInputs.WaitingCount == 1,
                "a real in-flight steer appears inline without opening the queue tray");
            root.Input.Draft.Text = "Future draft";
            transport.Hold = false;
            await Wait(host, () => !root.IsBusy && root.PendingInputs.WaitingCount == 0, "host accepted the steer", 16000);
            await Pump(host, 14);
            var delivered = TurnContent.Read(root.Data.SelectedTurns.Single());
            var rich = shell.GetVisualDescendants().OfType<ChatPresentationRowPresenter>()
                .Count(x => x.Content is ChatMessagePresentationRow row && row.Node.Message == steer);
            var plain = Find<Control>(shell, "Steer.Delivered") is not null ? 1 : 0;
            check(transport.Requests == before + 2 && delivered.Steers.Count == 1 && delivered.Steers[0].Message == steer &&
                root.Input.Draft.Text == "Future draft" && Find<Control>(shell, "Steer.Pending") is null && rich + plain == 1,
                $"the accepted steer transfers to history exactly once, preserving a newer draft (requests {transport.Requests - before}, steers {delivered.Steers.Count}, rich {rich}, plain {plain})");
        }
        finally
        {
            transport.Hold = false;
            bridge.Model.Settings.ChatWindow.AutomaticallyGenerateTitle = autoTitle;
            tracker.Changed -= shell.Refresh;
            shell.Dismiss(false);
            bridge.Model.Settings.Model.CustomAssistants.Remove(assistant);
        }
    }

    private static async Task DeliveredAsync(IModTestContext host, ChatBridge bridge, string output, Action<bool, string> check)
    {
        var root = bridge.Manager.CreateChat(true);
        var correction = new UserChatMessage("Take the coastal route", []) { DeliveryMode = ChatInputDeliveryMode.Steer };
        await root.DispatchAsync(() =>
        {
            root.Data.StartTurn(new UserChatMessage("Plan a shore walk", []));
            root.Data.Append(ActivityChecks.Example(false));
            root.Data.Append(correction);
            var final = new AssistantChatMessage();
            final.AddSpan(new AssistantChatMessageTextSpan("Follow the sea wall."));
            root.Data.Append(final);
        });
        await Pump(host, 12);
        foreach (var activities in new[] { true, false })
        {
            bridge.Settings.ShowActivities = activities;
            using var shell = new FloatingChat(bridge);
            shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
            await Pump(host, 22);
            var content = TurnContent.Read(root.Data.SelectedTurns.Single());
            check(content.Steers is [{ BeforeReply: 1 }] && content.Steers[0].Message == correction &&
                !content.Answer().Contains(correction.Content) && content.Answer().EndsWith("Follow the sea wall."),
                "copy or quote always excludes the user's interleaved direction");
            var rows = shell.GetVisualDescendants().OfType<ChatPresentationRowPresenter>().Select(x => x.Content).ToArray();
            if (activities)
            {
                check(rows.OfType<ChatMessagePresentationRow>().SingleOrDefault()?.Node.Message == correction &&
                    rows.OfType<ProcessSummaryPresentationRow>().SingleOrDefault() is { IsExpanded: false },
                    "a delivered steer survives folding the native process, without duplicating the initial question");
                rows.OfType<ProcessSummaryPresentationRow>().Single().IsExpanded = true;
                await Pump(host, 14);
                check(shell.GetVisualDescendants().OfType<ChatPresentationRowPresenter>()
                    .Count(x => x.Content is ChatMessagePresentationRow) == 1, "expanding the process retains only one steer");
                rows.OfType<ProcessSummaryPresentationRow>().Single().IsExpanded = false;
                await Pump(host, 6);
            }
            else
            {
                var steer = Find<Control>(shell, "Steer.Delivered");
                var transcript = shell.GetVisualDescendants().Where(v => v is BufferedMarkdownRenderer || v == steer).ToArray();
                check(transcript is [BufferedMarkdownRenderer, StackPanel, BufferedMarkdownRenderer] &&
                    shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == correction.Content),
                    "with activities disabled the steer stays between the original answer buffers");
            }
            Save((Control)shell.Content!, output, activities ? "steer-folded" : "steer-simple", 1.5);
            shell.Dismiss(false);
        }
    }
}
