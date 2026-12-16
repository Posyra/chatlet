using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Everywhere.Interop;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class OutsideChecks
{
    private sealed class Watcher : OverlayInputWatcherBase
    {
        public int Active { get; private set; }
        public override bool IsSupported => true;
        protected override void StartWatching() => Active++;
        protected override void StopWatching() => Active--;
        public void Key() => HandleKeyPressed(false);
        public void ClickAt(PixelPoint point) => HandlePointerPressed(point);
        public void ScrollAt(PixelPoint point) => HandlePointerScrolled(point);
    }

    public static async Task RunAsync(IModTestContext host, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var s = new ChatletSettings { Motion = MotionChoice.Off, BlurDelay = 25 };
        var watcher = new Watcher();
        var pressed = false;
        var actions = new List<Intent>();
        var bridge = new ChatBridge(native, s, _ => false, actions.Add) { InputWatcher = watcher, PointerPressed = () => pressed };
        var chat = bridge.Manager.CreateChat(true);
        chat.Input.Draft.Text = "Only this draft";
        using var floating = new FloatingChat(bridge);
        floating.Present(ViewChoice.Bubble, AnchorChoice.Center, null, false);
        await Pump(host, 8);
        var outside = new PixelPoint(-5900, -600);
        check(watcher.Active == 1 && s.FoldOnOutsideClick, "a passive bubble arms one outside-click watch by default");
        watcher.Key(); await Pump(host);
        watcher.ScrollAt(outside); await Pump(host);
        pressed = true;
        watcher.ClickAt(new(floating.Position.X + 30, floating.Position.Y + 28)); await Pump(host);
        check(actions.Count == 0, "typing, wheel events and clicks on the bubble never fold the editor");
        bridge.IsPicking = true;
        watcher.ClickAt(outside); await Pump(host);
        bridge.IsPicking = false;
        var editor = Find<ChatTextEditor>(floating, "Editor")!;
        using (editor.BeginComposition()) { watcher.ClickAt(outside); await Pump(host); }
        check(actions.Count == 0, "file dialogs and unfinished input method candidates suppress outside dismissal");
        watcher.ClickAt(outside);
        floating.BeginCapture();
        floating.BeginCapture();
        floating.EndCapture();
        floating.UpdateSettings();
        await Pump(host, 7);
        check(watcher.Active == 0 && actions.Count == 0 && floating.IsVisible && Find<ChatTextEditor>(floating, "Editor") == editor,
            "the frozen view ignores a queued outside click, nested capture and settings refresh without replacing the editor");
        floating.EndCapture();
        check(watcher.Active == 1 && !native.IsVisible, "the last capture release arms exactly one outside watcher without raising full chat");
        s.IsPinned = true; floating.UpdateSettings();
        watcher.ClickAt(outside); await Pump(host);
        check(watcher.Active == 0 && actions.Count == 0, "pinning disarms the outside watch");
        s.IsPinned = false; floating.UpdateSettings();
        await Task.Run(() => watcher.ClickAt(outside));
        await Pump(host, 7);
        check(actions.SequenceEqual([Intent.AutoFold]) && chat.Input.Draft.Text == "Only this draft",
            "a real host overlay dismissal from a worker requests one passive fold without losing text");
        floating.Present(ViewChoice.Capsule, null, null, false);
        await Pump(host);
        check(watcher.Active == 0, "no input observer remains in capsule mode");
        Click(floating, Find<Control>(floating, "CapsuleGrip")!);
        check(actions.Last() == Intent.Expand, "clicking the capsule requests a return to the bubble");
        floating.Present(ViewChoice.Bubble, null, null, true);
        await Pump(host);
        watcher.ClickAt(outside);
        pressed = false;
        await Pump(host, 7);
        check(actions.Count == 3 && actions.Last() == Intent.AutoFold,
            "an outside click released before the UI callback still folds exactly once");
        pressed = true;
        watcher.ClickAt(outside);
        floating.Dismiss(false);
        await Pump(host, 7);
        check(watcher.Active == 0 && actions.Count == 3, "hiding cancels a queued outside click and removes its observer");
    }
}
