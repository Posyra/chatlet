using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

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
        var pick = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = floating.ImportAsync(() => pick.Task);
        var next = bridge.Manager.CreateChat(true);
        floating.Refresh();
        pick.SetResult(files);
        await pending;
        await Pump(host, 7);
        check(!bridge.IsPicking && next.Input.Draft.Attachments.Count == 0 && draft.Attachments.Count == 2 && !native.IsVisible,
            "changing conversations while a picker is open cannot attach files to either draft");
        await floating.ImportAsync(() => Task.FromResult(Array.Empty<string>()));
        var bubble = floating.GetVisualDescendants().OfType<BubbleView>().Single();
        bubble.Insert("A drop of text");
        await Pump(host, 4);
        check(bridge.Current.Input.Draft.Text == "A drop of text" && model.Requests == count && !native.IsVisible,
            "text drops edit the current draft and dismissal sends nothing");
    }
}
