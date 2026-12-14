using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DynamicData;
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
        KeyPress(shell, Key.Escape);
        await Pump(host, 5);
        check(shell.IsVisible && Find<ChatTextEditor>(shell,"Editor")?.IsEffectivelyVisible == true, "Escape dismisses the menu first");
        popups.Clear();
        root.Input.Draft.Text = "Keep the draft";
        var captures = picker.ScreenshotAttempts;
        picker.Cancel = true;
        try
        {
            Click(shell, Find<Button>(shell,"Add")!);
            await Pump(host,9);
            var shot = popups["Screenshot"];
            var retained = shot.FindAncestorOfType<ScrollViewer>();
            shot.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(host, () => picker.ScreenshotAttempts == captures+1 && !bridge.Model.TakeScreenshotCommand.IsRunning, "canceling the menu capture");
            await Pump(host,5);
            check(retained is { Content: null, Parent: null }, "dismissing an action menu detaches its scroll template from the actions");
            check(shell.IsVisible && !chat.IsVisible && shell.Position == previewAt && root == bridge.Current && root.Input.Draft.Text == "Keep the draft" &&
                root.Input.Draft.Attachments.Count == 0, "canceling a capture from the actual + menu restores that bubble, its location and draft");
        }
        finally { picker.Cancel = false; }
        s.ScreenshotView = ViewChoice.Capsule;
        bridge.Run(Intent.Screenshot);
        await Wait(host, () => picker.ScreenshotAttempts == captures+2 && !bridge.Model.TakeScreenshotCommand.IsRunning,
            "admission of the second synthetic screenshot", 18000);
        await Pump(host,5);
        check(Find<Control>(shell,"Capsule")?.IsEffectivelyVisible == true && root.Input.Draft.Attachments.SingleOrDefault() is FileAttachment { IsImage: true } &&
            root == bridge.Current && root.Input.Draft.Text == "Keep the draft" && offline.Requests == requests,
            $"an accepted screenshot from within a bubble follows its own rule and does not start a new conversation (shell={shell.IsVisible}, chat={chat.IsVisible}, capsule={Find<Control>(shell,"Capsule")?.IsEffectivelyVisible}, same={root == bridge.Current}, draft={root.Input.Draft.Text?.Length}, attachments={root.Input.Draft.Attachments.Count}, requests={offline.Requests-requests})");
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
        bridge.Manager.CreateChat(false);
    }
}
