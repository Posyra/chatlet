using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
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
        shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 14);
        Click(shell, Find<Button>(shell,"Tray")!);
        await Pump(host, 8);
        check(shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Compare routes" && t.IsEffectivelyVisible),
            "the expandable composer tray shows the real host checklist");
        Save((Control)shell.Content!, output, "tasks-and-queue", 1.5);
        Click(shell, Find<Button>(shell,"Queue.Toggle")!);
        await Pump(host);
        check(pending.IsSteer && current.PendingInputs.WaitingCount == 1, "the queue command changes delivery mode in place");
        Click(shell, Find<Button>(shell,"Queue.Edit")!);
        await Pump(host, 8);
        shell.Refresh();
        check(current.Input.Draft.Text == "First\nNext" && current.PendingInputs.WaitingCount == 0 && model.Requests == calls,
            "withdrawing a queue entry appends to the draft without sending it");
        KeyPress(shell, Key.Escape);
        check(shell.IsOpen && Find<Button>(shell,"Queue.Toggle")?.IsEffectivelyVisible != true,
            "Escape closes task detail before folding");
        bridge.Manager.CreateChat(true);
        shell.Refresh();
        await Pump(host);
        check(!shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Compare routes"), "a new conversation clears the old checklist");
    }
}
