using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.VisualTree;
using DynamicData;

using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class AttachmentChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var count = model.Requests;
        var settings = new ChatletSettings { Motion = MotionChoice.Off };
        var bridge = new ChatBridge(native, settings, _ => false, _ => { });
        var current = bridge.Manager.CreateChat(true);
        current.Input.Draft.Text = "Keep me";
        using var floating = new FloatingChat(bridge);
        floating.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 7);
        check(DragDrop.GetAllowDrop(floating) && !native.IsVisible, "the bubble owns a drop surface without showing the native window");
        var note = Path.Combine(host.DataDirectory, "route.md");
        await File.WriteAllTextAsync(note, "A short walk from the pier");
        string[] files = [Path.GetFullPath("tests/fixtures/bay.png"), note];
        var ready = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var import = floating.ImportAsync(() => ready.Task);
        check(bridge.IsPicking && !native.IsVisible, "opening an attachment chooser leaves the full chat hidden");
        ready.SetResult(files);
        await import;
        await Pump(host, 15);
        var draft = current.Input.Draft;
        check(!bridge.IsPicking && draft.Attachments is [FileAttachment { IsImage: true }, FileAttachment { IsImage: false }] &&
            draft.Text == "Keep me" && !native.IsVisible && model.Requests == count, "mixed image and document input uses the host importer without sending");
        Save((Control)floating.Content!, output, "mixed-attachments", 1.5);
        var tiles = floating.GetVisualDescendants().OfType<AttachmentTile>().ToArray();
        var remove = Find<Button>(tiles[1], "Attachment.Remove")!;
        var preview = Find<Button>(tiles[0], "Attachment.Preview")!;
        await Wait(host, () => preview.IsHitTestVisible, "shared thumbnail");
        var image = Find<Image>(tiles[0], "Attachment.Image")!;
        check(tiles.Length == 2 && tiles[0].Bounds.Height is >= 42 and <= 48 &&
            image.Source == ((FileAttachment)draft.Attachments[0]).Image && tiles[1].GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "route.md"),
            "the draft exposes a host-owned thumbnail, a document name and separate remove targets");
        Click(floating, preview);
        await Pump(host, 9);
        var viewer = floating.OwnedWindows.OfType<ViewerWindow>().SingleOrDefault();
        check(viewer is { IsVisible: true } && floating.Mode == ViewChoice.Bubble && !native.IsVisible && draft.Attachments.Count == 2,
            "previewing a picture keeps its owning bubble and does not call up full chat");
        viewer?.Close();
        await Pump(host);
        var selection = new TextSelectionAttachment("A quotation from the bay, with a long description and multiple lines.\nSecond line.");
        draft.AttachmentsSource.Add(selection);
        floating.Refresh();
        await Pump(host);
        var quote = floating.GetVisualDescendants().OfType<AttachmentTile>().Last();
        var middle = quote.TranslatePoint(new Point(10, 10), floating)!.Value;
        floating.MouseMove(middle);
        floating.MouseDown(middle, MouseButton.Middle);
        floating.MouseUp(middle, MouseButton.Middle);
        await Pump(host);
        check(draft.Attachments.Count == 2 && !draft.Attachments.Contains(selection) && draft.Text == "Keep me",
            "middle-click removes exactly the selected card and preserves the text");
        var pick = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = floating.ImportAsync(() => pick.Task);
        var next = bridge.Manager.CreateChat(true);
        floating.Refresh();
        pick.SetResult(files);
        await pending;
        await Pump(host, 7);
        check(!bridge.IsPicking && next.Input.Draft.Attachments.Count == 0 && draft.Attachments.Count == 2 && !native.IsVisible,
            "changing conversations while a picker is open cannot attach files to either draft");
        remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(draft.Attachments.Count == 2 && image.Source is null, "the old strip releases previews and ignores stale remove clicks");
        await floating.ImportAsync(() => Task.FromResult(Array.Empty<string>()));
        var bubble = floating.GetVisualDescendants().OfType<BubbleView>().Single();
        bubble.Insert("A drop of text");
        await Pump(host, 4);
        check(bridge.Current.Input.Draft.Text == "A drop of text" && model.Requests == count && !native.IsVisible,
            "text drops edit the current draft and dismissal sends nothing");
        await ModAttachmentChecks.RunAsync(host, floating, bridge, output, check);
        await NarrowAsync(host, bridge, settings, draft.Attachments.ToArray(), output, check);
    }

    private static async Task NarrowAsync(IModTestContext host, ChatBridge bridge, ChatletSettings settings, ChatAttachment[] sample,
        string output, Action<bool, string> check)
    {
        settings.BubbleWidth = 320;
        settings.BubbleHeight = 278;
        var current = bridge.Manager.CreateChat(true);
        var draft = current.Input.Draft;
        draft.Text = string.Join('\n', Enumerable.Repeat("A longer question near the shore", 9));
        foreach (var attachment in sample) draft.AttachmentsSource.Add(attachment);
        draft.AttachmentsSource.Add(new TextSelectionAttachment("A long selection…"));
        using var window = new FloatingChat(bridge);
        window.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 8);
        var submit = Find<Button>(window, "Send")!;
        var border = Find<BubbleView>(window, "Bubble") ?? window.GetVisualDescendants().OfType<BubbleView>().Single();
        var last = submit.TranslatePoint(new Point(0, submit.Bounds.Height), border)!.Value;
        check(last.Y < border.Bounds.Height - 3 && border.Bounds.Width <= 320,
            $"wrapping attachments and long drafts keep the send target inside a narrow bubble ({last.Y:N1} of {border.Bounds.Height:N1})");
        Save((Control)window.Content!, output, "narrow-attachments", 1.5);
        var first = Find<Button>(window, "Attachment.Remove")!;
        Click(window, first);
        await Pump(host, 4);
        check(draft.Attachments.Count == 2 && !draft.Attachments.Contains(sample[0]), "the corner remove button targets its own image");
        draft.Text = string.Empty;
        foreach (var item in draft.Attachments.ToArray()) draft.RemoveAttachment(item);
        await current.DispatchAsync(() =>
        {
            current.Data.StartTurn(new UserChatMessage("Which route has the best views?", [.. sample, new TextSelectionAttachment("Cliff path"), new TextSelectionAttachment("Boardwalk") ]));
            var answer = new AssistantChatMessage();
            answer.AddSpan(new AssistantChatMessageTextSpan("Follow the path to the lighthouse."));
            current.Data.Append(answer);
        });
        settings.BubbleHeight = 500;
        window.Refresh();
        await Pump(host, 8);
        var more = Find<Button>(window, "Message.MoreAttachments")!;
        var question = Find<Border>(window, "Question")!;
        check(question.GetVisualDescendants().OfType<AttachmentTile>().Count() == 3 && more is { IsEffectivelyVisible: true },
            "a sent question displays the first three attachments and a deliberate expand action");
        more!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host);
        var all = question.GetVisualDescendants().OfType<AttachmentTile>().ToArray();
        check(all.Length == 4 && all.All(tile => tile.TranslatePoint(new Point(tile.Bounds.Width, 0), question)?.X <= question.Bounds.Width) &&
            Find<Button>(question, "Attachment.Remove") is null, "all sent cards wrap within narrow questions and stay read-only");
        Save((Control)window.Content!, output, "message-attachments", 1.5);
    }
}
