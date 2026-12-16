using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DynamicData;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Messages;
using Everywhere.I18N;
using Everywhere.Chat.Plugins;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Interop;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class SceneChecks
{
    public static async Task RunAsync(IModTestContext host, Action<bool,string> check)
    {
        var chat = host.Services.GetRequiredService<ChatWindow>();
        var picker = (VirtualPicker)host.Services.GetRequiredService<IScreenSelectionService>();
        var offline = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = offline.Requests;
        chat.Hide();
        var s = new ChatletSettings { ShouldPreviewSelection = true, Motion = MotionChoice.Off, Anchor = AnchorChoice.BottomLeft,
            ManualAnchor = AnchorChoice.TopRight, Prompt1Name = "A small test", Prompt1Text = "A follow-up" };
        using var windows = new RoutingChecks();
        using var session = new ChatSession(host.Services, s, _ => false, host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Scenes"));
        session.Start();
        var bridge = session.Bridge;
        var root = bridge.Manager.CreateChat(false);
        var first = new TextSelectionAttachment("the incoming tide");
        root.Input.Draft.AttachmentsSource.Add(first);
        await Pump(host, 12);
        var shell = windows.Bubble ?? throw new InvalidOperationException("Passive selection did not open");
        check(!chat.IsVisible && shell.IsVisible && !shell.ShowActivated && offline.Requests == requests && root.Input.Draft.Attachments.Single() == first,
            "an opt-in selection preview does not request focus or send the selected text");
        root.Input.Draft.RemoveAttachment(first);
        await Pump(host);
        var previewAt = shell.Position;
        var popups = new Dictionary<string,Button>();
        using var loaded = Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
        {
            if (AutomationProperties.GetAutomationId(button) is { } id && id.StartsWith("Chatlet.Menu.", StringComparison.Ordinal))
                popups[id[13..]] = button;
        }, RoutingStrategies.Direct, true);
        KeyPress(shell, Key.F10, KeyModifiers.Shift);
        await Pump(host,9);
        check(popups.TryGetValue("Settings", out var settings) && settings.IsEffectivelyVisible, "Shift+F10 anchors the menu to the empty one-line editor");
        check(popups["New"].IsKeyboardFocusWithin, "Shift+F10 focuses the first action for keyboard navigation");
        KeyPress(shell, Key.Escape);
        await Pump(host, 5);
        check(shell.IsVisible && Find<ChatTextEditor>(shell,"Editor")?.IsEffectivelyVisible == true, "Escape dismisses the menu first");
        popups.Clear();
        root.Input.Draft.Text = "Keep the draft";
        var reveals = 0;
        void TrackOpen(object? sender, EventArgs e) => reveals++;
        chat.Opened += TrackOpen;
        var captures = picker.ScreenshotAttempts;
        picker.Cancel = true;
        try
        {
            Click(shell, Find<Button>(shell,"Add")!);
            await Pump(host,9);
            var shot = popups["Screenshot"];
            var retained = shot.FindAncestorOfType<ScrollViewer>();
            shot.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(host, () => picker.ScreenshotAttempts == captures+1 && !bridge.Model.TakeScreenshotCommand.IsRunning && !bridge.IsPicking, "canceling the menu capture");
            await Pump(host,5);
            check(retained is { Content: null, Parent: null }, "dismissing an action menu detaches its scroll template from the actions");
            check(shell.IsVisible && !chat.IsVisible && shell.Position == previewAt && root == bridge.Current && root.Input.Draft.Text == "Keep the draft" &&
                root.Input.Draft.Attachments.Count == 0, "canceling a capture from the actual + menu restores that bubble, its location and draft");
        }
        finally { picker.Cancel = false; }
        s.ScreenshotView = ViewChoice.Capsule;
        bridge.Run(Intent.Screenshot);
        await Wait(host, () => picker.ScreenshotAttempts == captures+2 && !bridge.Model.TakeScreenshotCommand.IsRunning && !bridge.IsPicking,
            "admission of the second synthetic screenshot", 18000);
        await Pump(host,5);
        check(Find<Control>(shell,"Capsule")?.IsEffectivelyVisible == true && root.Input.Draft.Attachments.SingleOrDefault() is FileAttachment { IsImage: true } &&
            root == bridge.Current && root.Input.Draft.Text == "Keep the draft" && offline.Requests == requests,
            $"an accepted screenshot from within a bubble follows its own rule and does not start a new conversation (shell={shell.IsVisible}, chat={chat.IsVisible}, capsule={Find<Control>(shell,"Capsule")?.IsEffectivelyVisible}, same={root == bridge.Current}, draft={root.Input.Draft.Text?.Length}, attachments={root.Input.Draft.Attachments.Count}, requests={offline.Requests-requests})");
        bridge.Run(Intent.Expand);
        bridge.Run(Intent.Screenshot);
        await Wait(host, () => !bridge.IsPicking, "duplicate screenshot");
        check(!chat.IsVisible && shell.IsVisible && root.Input.Draft.Attachments.Count == 1 && root.Input.Draft.Text == "Keep the draft",
            "a duplicate screenshot cannot insert the image twice");
        picker.Fail = true;
        try { bridge.Run(Intent.Screenshot); await Pump(host, 4); }
        finally { picker.Fail = false; }
        check(!bridge.IsPicking && !chat.IsVisible && shell.IsVisible && offline.Requests == requests,
            "a denied picker returns to the same compact sheet without sending or showing full chat");
        bridge.Run(Intent.Screenshot);
        bridge.Run(Intent.Hide);
        await Wait(host, () => !bridge.IsPicking, "interrupted local picker");
        check(!shell.IsVisible && !chat.IsVisible && root.Input.Draft.Attachments.Count == 1,
            "a late picker cannot revive a hidden bubble or insert a second attachment");
        bridge.Run(Intent.Expand);
        s.UseInlineRequests = false;
        using (var cancel = new CancellationTokenSource())
        {
            var request = root.UserInterfaceBroker.HandleConsentRequestAsync(new DirectLocaleKey("Fixture"), null,
                RequestConsentRememberMasks.AllowOnce, null, cancellationToken: cancel.Token);
            await Pump(host, 7);
            bridge.Submit();
            check(shell.IsVisible && !chat.IsVisible && Find<Button>(shell, "Notice") is { IsEffectivelyVisible: true } &&
                !request.IsCompleted && requests == offline.Requests, "host-only consent waits behind a deliberate open action");
            bridge.Run(Intent.Fold);
            await Pump(host, 4);
            check(!request.IsCompleted && !chat.IsVisible && Find<Control>(shell, "Capsule")?.IsEffectivelyVisible == true,
                "a host-only consent can also wait in the capsule");
            cancel.Cancel();
            try { await request; } catch (OperationCanceledException) { }
        }
        s.UseInlineRequests = true;
        chat.Opened -= TrackOpen;
        check(reveals == 0, $"both cancel and admission stay compact for the entire capture ({reveals} native reveals)");
        bridge.Run(Intent.Expand);
        s.IsAutoHeight = false;
        await Pump(host,6);
        popups.Clear();
        Click(shell, Find<Button>(shell,"Prompts")!);
        await Pump(host,7);
        popups["Prompt1"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host,6);
        check(root.Input.Draft.Text == "Keep the draft\nA follow-up" && offline.Requests == requests && root.Input.Draft.Attachments.Count == 1,
            "a custom follow-up appends to the draft without losing its image or sending");
        bridge.Run(Intent.Hide);
        s.IsAutomatic = false;
        root.Input.Draft.AttachmentsSource.Add(new TextSelectionAttachment("a different selected passage"));
        await Pump(host,8);
        check(!shell.IsVisible && !chat.IsVisible, "pausing rules also pauses passive selection previews");
        bridge.Run(Intent.Expand);
        await Pump(host,8);
        check(shell.IsVisible && shell.Position.X > previewAt.X && offline.Requests == requests, "manual launch works while paused and uses its own anchor");
        s.HasTitleButton = false;
        await Pump(host);
        check(Entry(chat) is null, "the title action can be removed independently of the bubble");
        bridge.Run(Intent.Hide);
        await Pump(host);
        s.IsAutomatic = true;
        s.ActivationView = ViewChoice.Capsule;
        s.FreshView = ViewChoice.Full;
        s.ResumeView = ViewChoice.Full;
        s.ShouldPreviewSelection = false;
        var chatSettings = bridge.Model.Settings.ChatWindow;
        var originalNew = chatSettings.AlwaysStartNewChat;
        try
        {
            chatSettings.AlwaysStartNewChat = true;
            WeakReferenceMessenger.Default.Send<ApplicationMessage>(new ShowWindowMessage(ShowWindowMessage.ChatWindow));
            await Pump(host,10);
            check(root == bridge.Current && shell.IsVisible && !chat.IsVisible && Find<Control>(shell,"Capsule")?.IsVisible == true,
                "a Dock or tray resume applies the activation rule but never invokes AlwaysStartNewChat");
            bridge.Run(Intent.Hide);
            await Pump(host);
            s.ActivationView = ViewChoice.Bubble;
            WeakReferenceMessenger.Default.Send(new ActivateChatSessionMessage());
            await Pump(host,12);
            check(root != bridge.Current && shell.IsVisible && !chat.IsVisible && Find<ChatTextEditor>(shell,"Editor")?.IsEffectivelyVisible == true &&
                root.Input.Draft.Text == "Keep the draft\nA follow-up", "the actual chat shortcut and Home start action respect the host’s new-chat policy and the bubble rule");
            bridge.Run(Intent.Hide);
            await Pump(host);
            var other = bridge.Current;
            other.Input.Draft.Text = "Leave this in the old conversation";
            s.ScreenshotView = ViewChoice.Bubble;
            picker.Cancel = true;
            await bridge.Model.TakeScreenshotCommand.ExecuteAsync(null);
            picker.Cancel = false;
            await Pump(host,6);
            check(bridge.Current == other && !shell.IsVisible && !chat.IsVisible, "canceling an external screenshot keeps previously hidden windows hidden");
            await bridge.Model.TakeScreenshotCommand.ExecuteAsync(null);
            await Pump(host,12);
            check(shell.IsVisible && !chat.IsVisible && bridge.Current == other && other.Input.Draft.Attachments.SingleOrDefault() is FileAttachment { IsImage: true } &&
                other.Input.Draft.Text == "Leave this in the old conversation" && offline.Requests == requests,
                "the first external screenshot reuses the blank new-chat draft selected by the host");
            bridge.Run(Intent.Hide);
            await Pump(host);
            await other.DispatchAsync(() =>
            {
                other.Data.StartTurn(new UserChatMessage("A saved question", []));
                var prior = new AssistantChatMessage();
                prior.AddSpan(new AssistantChatMessageTextSpan("An earlier answer"));
                other.Data.Append(prior);
            });
            await Pump(host,6);
            await bridge.Model.TakeScreenshotCommand.ExecuteAsync(null);
            await Pump(host,12);
            check(shell.IsVisible && !chat.IsVisible && bridge.Current != other && bridge.Current.Input.Draft.Attachments.SingleOrDefault() is FileAttachment { IsImage: true } &&
                other.Input.Draft.Text == "Leave this in the old conversation" && offline.Requests == requests,
                "the external screenshot shortcut starts a fresh chat for a conversation with history and never sends it");
            bridge.Run(Intent.Hide);
        }
        finally
        {
            chatSettings.AlwaysStartNewChat = originalNew;
            picker.Cancel = false;
        }
        bridge.Run(Intent.Expand);
        var previous = bridge.Current;
        var previousCount = previous.Input.ActiveDraft.Attachments.Count;
        bridge.Run(Intent.Pick);
        var interrupted = bridge.Manager.CreateChat(false);
        await Wait(host, () => !bridge.IsPicking, "picker after navigation");
        check(bridge.Current == interrupted && previous.Input.ActiveDraft.Attachments.Count == previousCount &&
            !interrupted.Input.HasContent && !chat.IsVisible, "navigation during a pick discards the unclaimed anchor without redirecting it");
        bridge.Run(Intent.Pick);
        await Wait(host, () => !bridge.IsPicking, "compact element picker");
        check(interrupted.Input.ActiveDraft.Attachments.SingleOrDefault() is VisualElementAttachment { IsElementValid: true } && !chat.IsVisible && shell.IsVisible,
            "a compact element picker transfers a live anchor into the same draft");
        interrupted.Input.Draft.Text = "Do not resurrect this window";
        bridge.Run(Intent.Full);
        s.Motion = MotionChoice.Full;
        await Pump(host, 8);
        bridge.Run(Intent.Expand);
        bridge.Run(Intent.Hide);
        await Pump(host, 20);
        check(!shell.IsVisible && !chat.IsVisible && chat.Opacity == 1 && interrupted == bridge.Current &&
            interrupted.Input.Draft.Text == "Do not resurrect this window", "hiding during the main window fade cannot bring full chat back");
        bridge.Run(Intent.Full);
        await Pump(host, 5);
        bridge.Run(Intent.Expand);
        bridge.Run(Intent.Full);
        await Wait(host, () => !shell.IsVisible && chat.IsVisible && chat.Opacity == 1, "the immediate full reversal to commit", 1400);
        check(!shell.IsVisible && chat.IsVisible && chat.Opacity == 1 && interrupted == bridge.Current && offline.Requests == requests,
            "reversing the handoff immediately restores exactly one visible full chat");
        chat.Hide();
        bridge.Manager.CreateChat(false);
    }
}
