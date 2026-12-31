using Avalonia.Controls;
using Avalonia.Input;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Storage;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class ConversationAssistantChecks
{
    public static async Task RunAsync(IModTestContext host, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var prefs = native.ViewModel.Settings;
        var model = prefs.Model;
        var before = model.SelectedCustomAssistant;
        var autoTitle = prefs.ChatWindow.AutomaticallyGenerateTitle;
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = transport.Requests;
        var chatAssistant = BubbleChecks.AddAssistant(prefs, "Harbor pilot");
        var fallback = BubbleChecks.AddAssistant(prefs, "Day guide");
        chatAssistant.Configuration.ModelId = "harbor-fixture";
        fallback.Configuration.ModelId = "guide-fixture";
        model.SelectedCustomAssistant = chatAssistant;
        var bridge = new ChatBridge(native, new() { Motion = MotionChoice.Off, IsAutoHeight = false }, _ => false, _ => { });
        var manager = bridge.Manager;
        var original = manager.CreateChat(false);
        using var shell = new FloatingChat(bridge);
        using var tracker = new SceneTracker(bridge);
        tracker.Changed += shell.Refresh;
        try
        {
            prefs.ChatWindow.AutomaticallyGenerateTitle = false;
            shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
            await Pump(host, 12);
            var selector = Find<ChatCustomAssistantSelector>(shell, "Assistant")!;
            selector.SelectedItem = fallback;
            await Pump(host);
            check(model.SelectedCustomAssistant == fallback && original.Data.Metadata.CustomAssistantId is null,
                "a blank chat changes the host default without pinning a new conversation");
            await original.DispatchAsync(() => original.Data.StartTurn(new UserChatMessage("First route", [])));
            original.Input.Draft.Text = "Draft A";
            await manager.FlushPendingSavesAsync();
            await Pump(host, 8);
            var index = model.CustomAssistants.IndexOf(chatAssistant);
            var key = index == 9 ? Key.D0 : Key.D1 + index;
            KeyPress(Find<ChatTextEditor>(shell, "Editor")!, key, OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control);
            await Wait(host, () => original.Data.Metadata.CustomAssistantId == chatAssistant.Id, "local assistant shortcut");
            await manager.FlushPendingSavesAsync();
            await Pump(host, 5);
            var history = await host.Services.GetRequiredService<IChatContextStorage>().ReadHistoryPageAsync(100);
            check(history.Items.Single(chat => chat.Id == original.Data.Metadata.Id).CustomAssistantId == chatAssistant.Id &&
                selector.SelectedItem == chatAssistant && model.SelectedCustomAssistant == fallback && transport.Requests == requests,
                "the keyboard shortcut saves the local assistant in the actual chat database without changing the default or sending");
            var other = manager.CreateChat(false);
            await other.DispatchAsync(() => other.Data.StartTurn(new UserChatMessage("Second route", [])));
            other.Input.Draft.Text = "Draft B";
            await manager.FlushPendingSavesAsync();
            await Pump(host, 8);
            check(selector.SelectedItem == fallback && bridge.Model.SelectedCustomAssistant == fallback &&
                original.Input.Draft.Text == "Draft A", "a second chat gets the default and cannot borrow the first draft");
            manager.CurrentMetadata = original.Data.Metadata;
            await Wait(host, () => manager.Current == original && selector.SelectedItem == chatAssistant, "restore the first assistant");
            check(Find<ChatTextEditor>(shell, "Editor")?.Text == "Draft A" && other.Input.Draft.Text == "Draft B",
                "navigating back restores the conversation assistant and draft together");
            Click(shell, Find<Button>(shell, "Send")!);
            await Wait(host, () => transport.Requests > requests && !original.IsBusy, "send using the restored assistant", 16000);
            check(transport.Requests == requests + 1 && transport.ModelId == "harbor-fixture" && model.SelectedCustomAssistant == fallback &&
                other.Input.Draft.Text == "Draft B", "a follow-up actually reaches the conversation model, never the unrelated global default");
            model.CustomAssistants.Remove(chatAssistant);
            await Wait(host, () => selector.SelectedItem == fallback, "fallback after deleting a non-default assistant");
            check(bridge.Model.SelectedCustomAssistant == fallback && other.Input.Draft.Text == "Draft B" && transport.Requests == requests + 1,
                "deleting a local-only assistant falls back to the host default without a second model call");
        }
        finally
        {
            tracker.Changed -= shell.Refresh;
            shell.Dismiss(false);
            model.CustomAssistants.Remove(chatAssistant);
            model.CustomAssistants.Remove(fallback);
            if (before is not null) model.SelectedCustomAssistant = before;
            prefs.ChatWindow.AutomaticallyGenerateTitle = autoTitle;
        }
    }
}
