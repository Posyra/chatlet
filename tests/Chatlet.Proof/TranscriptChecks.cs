using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class TranscriptChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var settings = new ChatletSettings { TurnCount = 2, ShowActivities = false, Motion = MotionChoice.Off };
        var bridge = new ChatBridge(native, settings, _ => false, _ => { });
        var root = bridge.Manager.CreateChat(true);
        root.Input.Draft.Text = "Before";
        var text = new AssistantChatMessageTextSpan("**Moonrise** starts here. ");
        var assistant = new AssistantChatMessage { IsBusy = true };
        assistant.AddSpan(new AssistantChatMessageReasoningSpan("NEVER SHOW THIS"));
        assistant.AddSpan(text);
        await root.DispatchAsync(() =>
        {
            foreach (var prompt in new[] { "First", "Second" })
            {
                root.Data.StartTurn(new UserChatMessage(prompt, []));
                var previous = new AssistantChatMessage();
                previous.AddSpan(new AssistantChatMessageTextSpan("Answer to " + prompt));
                root.Data.Append(previous);
            }
            root.Data.StartTurn(new UserChatMessage("Where can we see the moon?", [new TextSelectionAttachment("shoreline") ]));
            root.Data.Append(assistant);
        });
        var kit = Kit.For(settings);
        var copied = string.Empty;
        using var feed = new Transcript(bridge, kit, value => copied = value, value => bridge.TryAppend(value, true));
        var win = new Window { Width = 370, Height = 330, Content = new Border { Background = kit.Paper, Child = feed }, Background = kit.Paper, RequestedThemeVariant = kit.Theme };
        win.Show();
        try
        {
            feed.Reconcile();
            BufferedMarkdownRenderer[] Renderers() => win.GetVisualDescendants().OfType<BufferedMarkdownRenderer>().ToArray();
            await Wait(host, () => Renderers() is [_, { DocumentUpdate: not null }], "initial Markdown");
            var renderer = Renderers()[^1];
            check(Find<ScrollViewer>(win, "Feed") is { } feedScroll && !ShadUI.ScrollViewerAssist.GetIsScrollEdgeFadeEnabled(feedScroll),
                "the streaming feed can follow the last line without switching a full-viewport mask");
            check(feed.GetVisualDescendants().OfType<TurnView>().Count() == 2 && renderer.Source == text.ContentMarkdownBuilder,
                "the last two turns share their host text buffers");
            var version = renderer.DocumentUpdate!.Version;
            await root.DispatchAsync(() =>
            {
                for (var i = 0; i < 80; i++) text.ContentMarkdownBuilder.Append("sea ");
                assistant.IsBusy = false;
            });
            await Wait(host, () => renderer.DocumentUpdate?.Version == text.ContentMarkdownBuilder.Version, "stream update");
            check(renderer.DocumentUpdate?.Version > version && Renderers()[^1] == renderer, "streaming keeps the same parser and rendered control");
            var last = root.Data.SelectedTurns[^1];
            var content = TurnContent.Read(last);
            check(content.Replies.Count == 1 && content.HasReasoning && content.Answer() == text.Content && content.Preview(10) == "**Moonrise",
                "copy and peek exclude private reasoning and raw tool content");
            await Pump(host);
            check(renderer.StreamingRevealDuration == TimeSpan.Zero, "disabled motion does not hide visible text during a streaming frame");
            Save((Control)win.Content!, output,"stream",2);
            void Tap(string id) => feed.GetVisualDescendants().OfType<Button>().Last(b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Chatlet." + id)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tap("Copy"); Tap("Quote");
            check(copied == text.Content && bridge.Model.ChatInputAreaText!.StartsWith("Before\n> **Moonrise**") && root.Data.SelectedTurns.Count == 3,
                "explicit quote appends to the current draft and never sends it");
            // Force the two observable states instead of assuming the UI coalesces both
            // mutations. A rolled-back span can legitimately release its entire renderer.
            await root.DispatchAsync(() => assistant.TruncateSpans(1));
            await Wait(host, () => Renderers().Length == 1 && renderer.Source is null, "withdraw provisional text");
            check(TurnContent.Read(last).Answer() == "", "there is no stale answer during a rollback gap");
            var revised = new AssistantChatMessageTextSpan("Revised response");
            await root.DispatchAsync(() => assistant.AddSpan(revised));
            await Wait(host, () => Renderers() is [_, { DocumentUpdate: not null } latest] && latest.Source == revised.ContentMarkdownBuilder,
                "replacement for provisional span");
            check(renderer.Source is null && TurnContent.Read(last).Answer() == "Revised response", "the active renderer shows the replacement and releases provisional text");
            var other = bridge.Manager.CreateChat(true);
            feed.Reconcile();
            await Pump(host);
            check(Renderers().Length == 0 && other.Input.Draft.Text is null or "" && root.Input.Draft.Text!.StartsWith("Before"),
                "navigation drops old rows without borrowing an unsent draft");
            var lazy = new ChatMessageNode(Guid.NewGuid(), ChatMessageKind.User, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
            var unloaded = new ChatTurn(lazy);
            check(TurnContent.Read(unloaded).Question == string.Empty && !lazy.IsMessageLoaded, "a preview never materializes an unloaded message");
        }
        finally { win.Content = null; win.Close(); }
    }
}
