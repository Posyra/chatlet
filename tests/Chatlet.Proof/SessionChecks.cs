using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Storage;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class SessionChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = model.Requests;
        var settings = new ChatletSettings { Motion = MotionChoice.Off, BubbleWidth = 320 };
        using var windows = new RoutingChecks();
        using var session = new ChatSession(host.Services, settings, _ => false, host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Session"));
        native.Hide();
        session.Start();
        var opens = 0;
        void Opened(object? sender, EventArgs e) => opens++;
        native.Opened += Opened;
        try
        {
            var bridge = session.Bridge;
            var root = bridge.Manager.CreateChat(false);
            root.Input.Draft.Text = "Keep this draft";
            bridge.Run(Intent.Expand);
            await Pump(host, 8);
            var win = windows.Bubble!;
            var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
            Button Action(string id) => Find<Button>(win, id)!;
            bool Inside(string id) => Action(id) is { IsEffectivelyVisible: true } button &&
                button.TranslatePoint(default, win) is { } pos && pos.X >= 0 && pos.Y >= 0 &&
                pos.X + button.Bounds.Width <= win.Bounds.Width && pos.Y + button.Bounds.Height <= win.Bounds.Height;
            check(new[] { "InlineSession", "InlineHide", "InlineFull", "InlineMore", "Send" }.All(Inside) &&
                Find<ChatTextEditor>(win, "Editor")!.Bounds.Width >= 84, "one-row 320 DIP editor retains session, hide, expand and room to type");
            Save((Control)win.Content!, output, "session-empty", 2);
            Click(win, Action("InlineSession"));
            await Wait(host, () => !bridge.SwitchingSession, "switch to temporary");
            check(bridge.Current == root && root.Data.Metadata.IsTemporary && root.Input.Draft.Text == "Keep this draft",
                "single-row session switch retains a fresh draft in place");
            using (Find<ChatTextEditor>(win, "Editor")!.BeginComposition()) KeyPress(win, Key.G, primary);
            check(root.Data.Metadata.IsTemporary, "IME composition guards the retention shortcut");
            KeyPress(win, Key.G, primary);
            await Wait(host, () => !bridge.SwitchingSession, "save fresh chat");
            check(bridge.Current == root && !root.Data.Metadata.IsTemporary && root.Input.Draft.Text == "Keep this draft",
                "a fresh temporary chat can be made persistent by keyboard");
            var file = new TextSelectionAttachment("A short excerpt");
            root.Input.Draft.AttachmentsSource.Add(file);
            await Pump(host, 12);
            check(new[] { "Session", "Hide", "Full", "More", "Send" }.All(Inside), "attachment mode exposes the title actions at minimum width");
            Click(win, Action("Session"));
            await Wait(host, () => !bridge.SwitchingSession, "switch with a selection");
            check(root.Data.Metadata.IsTemporary && root.Input.Draft.Attachments.Single() == file, "changing retention preserves pending attachments");
            await root.DispatchAsync(() =>
            {
                root.Data.StartTurn(new UserChatMessage("Synthetic question", []));
                var answer = new AssistantChatMessage();
                answer.AddSpan(new AssistantChatMessageTextSpan("A reply to keep"));
                root.Data.Append(answer);
            });
            await Pump(host, 15);
            Save((Control)win.Content!, output, "session-keep", 2);
            Click(win, Action("Session"));
            await Wait(host, () => !bridge.SwitchingSession, "persist temporary conversation");
            await bridge.Manager.FlushPendingSavesAsync();
            var storage = host.Services.GetRequiredService<IChatContextStorage>();
            var saved = await storage.LoadMessagesAsync(root.Data.Metadata.Id, root.Data.SelectedTurns.Single().Id, default);
            var reply = saved.Values.OfType<AssistantChatMessage>().SingleOrDefault();
            check(!root.Data.Metadata.IsTemporary && root == bridge.Current &&
                reply?.Spans is [AssistantChatMessageTextSpan { Content: "A reply to keep" }] &&
                root.Input.Draft.Attachments.Single() == file && root.Input.Draft.Text == "Keep this draft",
                "the title button persists the original temporary conversation through native storage and retains its draft");
            reply?.Dispose();
            await Pump(host, 8);
            Click(win, Action("Session"));
            await Wait(host, () => !bridge.SwitchingSession, "switch from existing saved conversation");
            await Pump(host, 8);
            check(bridge.Current != root && !root.Data.Metadata.IsTemporary && root.Data.HasHistory &&
                root.Input.Draft.Text == "Keep this draft" && root.Input.Draft.Attachments.Contains(file) &&
                bridge.Current.Data.Metadata.IsTemporary && !bridge.Current.Input.HasContent && !bridge.Current.Data.HasHistory,
                "a saved history stays saved, its draft stays behind and temporary chat starts clean");
            Click(win, Action("InlineHide"));
            await Pump(host, 6);
            check(!win.IsVisible && !native.IsVisible, "inline hide closes the compact surface directly");
            settings.IsAutoHeight = false;
            bridge.Run(Intent.Expand);
            await Pump(host, 6);
            Click(win, Action("Hide"));
            await Pump(host, 6);
            check(!win.IsVisible && !native.IsVisible && opens == 0 && requests == model.Requests,
                "title hide and all retention switches never activate full chat or submit to the model");
        }
        finally
        {
            native.Opened -= Opened;
            session.Bridge.Run(Intent.Hide);
        }
    }
}
