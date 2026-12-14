using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using System.Runtime.InteropServices;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class StageChecks
{
    // Sample the real compositor at known points even if a busy runner takes longer to
    // render one frame than the entire fold. Other checks still use real elapsed time.
    private sealed class SampleClock : TimeProvider
    {
        private long? _sample;
        private long _offset;
        public override long GetTimestamp() => _sample ?? (base.GetTimestamp() + _offset);
        public void Freeze() => _sample = GetTimestamp();
        public void Step(int ms) => _sample = GetTimestamp() + ms * TimestampFrequency / 1000;
        public void Resume()
        {
            _offset = GetTimestamp() - base.GetTimestamp();
            _sample = null;
        }
    }

    private static bool ClearGutter(Control control, double scale)
    {
        var size = PixelSize.FromSize(control.Bounds.Size, scale);
        using var bitmap = new RenderTargetBitmap(size,new Vector(96*scale,96*scale));
        bitmap.Render(control);
        var pixels = new byte[size.Width*size.Height*4];
        var buffer = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { bitmap.CopyPixels(new PixelRect(size),buffer.AddrOfPinnedObject(),pixels.Length,size.Width*4); }
        finally { buffer.Free(); }
        int Alpha(int x,int y) => pixels[(x + y*size.Width)*4+3];
        return Enumerable.Range(0,size.Width).All(x => Alpha(x,0) < 3 && Alpha(x,size.Height-1) < 3) &&
               Enumerable.Range(0,size.Height).All(y => Alpha(0,y) < 3 && Alpha(size.Width-1,y) < 3) &&
               Alpha(size.Width/2,size.Height/2) > 220 && Alpha(size.Width/2,size.Height-(int)(scale*10)) is > 3 and < 150;
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var sample = new Window { WindowDecorations = WindowDecorations.None };
        try
        {
            var stage = new FloatingStage(sample);
            var control = new Border();
            stage.Bind(control,null);
            var screen = new Desktop(new(0,0,1366,768),1);
            var small = new SurfaceFrame(new(322,400),new(386,220),19,1,0);
            stage.Place(screen, small);
            sample.Show();
            stage.To(screen, small with { Position = new(322,300), Size = new(386,320) },MotionChoice.Full, 280);
            bool InFrame() => Math.Abs(control.Height + Canvas.GetTop(control) + 2 - stage.Painted.Size.Height) < .1;
            var aligned = InFrame();
            for (var i=0;i<10;i++) { await Pump(host,1); aligned &= InFrame() && control.Width == 384; }
            stage.Finish();
            check(aligned && InFrame() && control.Height == 318, "the composer follows every frame of a growing answer without changing text width");
        }
        finally { sample.Close(); }
        var native = host.Services.GetRequiredService<ChatWindow>();
        var s = new ChatletSettings { Motion = MotionChoice.Full, Duration = 184, ManualAnchor = AnchorChoice.Center, HasHoverPeek = true };
        var fired = new List<Intent>();
        var bridge = new ChatBridge(native, s, _ => false, fired.Add);
        var root = bridge.Manager.CreateChat(true);
        var clock = new SampleClock();
        using var floating = new FloatingChat(bridge, clock);
        var chatPosition = native.Position;
        var chatSize = native.ClientSize;
        floating.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host,25);
        var minimal = floating.ClientSize;
        var editor = Find<ChatTextEditor>(floating, "Editor");
        check(minimal.Height is >= 45 and <= 100 && editor is { IsEffectivelyVisible: true }, $"compact launch settles at {minimal}");
        floating.KeyTextInput("unsent draft");
        await Pump(host);
        check(root.Input.Draft.Text == "unsent draft", "the visible native editor owns initial keyboard focus");
        await root.DispatchAsync(() =>
        {
            root.Data.Metadata.Rename("海边散步");
            root.Data.StartTurn(new UserChatMessage("什么时候看海最漂亮？", []));
            var response = new AssistantChatMessage();
            response.AddSpan(new AssistantChatMessageTextSpan("在**日落前半小时**到海边吧。\n\n沿着堤岸往灯塔走，等第一盏路灯亮起。"));
            root.Data.Append(response);
        });
        floating.Refresh();
        await Pump(host,38);
        var expanded = floating.ClientSize;
        check(expanded.Height > minimal.Height + 90 && expanded.Height < s.BubbleHeight + 26,
            $"one short answer fits without unused blank space ({expanded})");
        Save((Control)floating.Content!, output, "stage", 2);
        foreach (var scale in new[] { 1d, 1.5, 2 })
            check(ClearGutter((Control)floating.Content!,scale), $"soft shadow reaches fully transparent edges at {scale:P0}");
        var grip = Find<Control>(floating, "Grip")!;
        var old = floating.Position;
        var p = grip.TranslatePoint(new Point(32, 22), floating)!.Value;
        floating.MouseMove(p);
        floating.MouseDown(p, MouseButton.Left);
        floating.MouseMove(p + new Point(68, 52), RawInputModifiers.LeftMouseButton);
        floating.MouseUp(p, MouseButton.Left);
        await Pump(host,14);
        check(floating.Position != old && Core.Dock.Parse(s.SavedPosition).HasValue, $"header drag stores a dock ({old} to {floating.Position})");
        var moved = floating.Position;
        floating.Dismiss(false);
        floating.Present(ViewChoice.Bubble, null, null, true, resume: true);
        await Pump(host,32);
        check(floating.Position == moved && floating.ClientSize == expanded, "a canceled picker resumes the exact location even with a different manual anchor");
        editor = Find<ChatTextEditor>(floating,"Editor");
        s.IsLocked = true;
        floating.MouseDown(p, MouseButton.Left);
        floating.MouseMove(p + new Point(40, 28), RawInputModifiers.LeftMouseButton);
        floating.MouseUp(p, MouseButton.Left);
        s.IsLocked = false;
        check(floating.Position == moved, "locked drag preserves placement");
        clock.Freeze();
        floating.Present(ViewChoice.Capsule, null, null, false);
        clock.Step(52);
        await Wait(host, () => Find<Control>(floating, "Capsule")?.Opacity is > 0 and < 1, "a partial capsule frame");
        check(editor is not null && Find<ChatTextEditor>(floating,"Editor") == editor,
            "both real surfaces participate in the transition");
        for (var i=0; i<7; i++)
        {
            floating.Present(i % 2 == 0 ? ViewChoice.Bubble : ViewChoice.Capsule, null, null, true);
            clock.Step(35);
            await Pump(host, 2);
        }
        clock.Step(300);
        await Wait(host, () => Find<Control>(floating, "Capsule") is null, "the last reversal to complete");
        clock.Resume();
        await Pump(host, 4);
        check(floating.ClientSize == expanded && floating.Position == moved && Find<ChatTextEditor>(floating,"Editor") == editor &&
            Find<Control>(floating,"Capsule") is null && root.Input.Draft.Text == "unsent draft", $"seven rapid reversals settle without resetting the draft, position or editor · {floating.ClientSize} vs {expanded}, {floating.Position} vs {moved} same editor {Find<ChatTextEditor>(floating,"Editor") == editor}");
        floating.Present(ViewChoice.Capsule, null, null, false);
        await Pump(host,23);
        check(floating.ClientSize.Width == s.CapsuleWidth + 26 && floating.ClientSize.Height == 68 && Find<ChatTextEditor>(floating,"Editor") is null,
            $"fold releases the renderer and shrinks the native hit surface ({floating.ClientSize})");
        var capsule = Find<Control>(floating,"CapsuleGrip")!;
        var center = capsule.TranslatePoint(new Point(49,18), floating)!.Value;
        floating.MouseMove(center);
        floating.MouseDown(center, MouseButton.Left);
        floating.MouseUp(center,MouseButton.Left);
        check(fired.LastOrDefault() == Intent.Expand, "a capsule click, unlike dragging, requests expansion");
        s.Motion = MotionChoice.Off;
        floating.Present(ViewChoice.Bubble, null, null, true);
        await Pump(host,15);
        check(floating.ClientSize == expanded && root.Input.Draft.Text == "unsent draft" &&
            Find<ChatTextEditor>(floating,"Editor") is { } renewed && renewed != editor, $"reopen restores current history and draft in a new editor with animations disabled · {floating.ClientSize} vs {expanded} at {floating.Position}");
        Save((Control)floating.Content!, output, "stage-after", 2);
        var resize = Find<Control>(floating, "Resize")!;
        var r = resize.TranslatePoint(new Point(8,8), floating)!.Value;
        floating.MouseMove(r); floating.MouseDown(r, MouseButton.Left);
        floating.MouseMove(r + new Point(82,72), RawInputModifiers.LeftMouseButton);
        floating.MouseUp(r + new Point(82,72), MouseButton.Left);
        await Pump(host);
        check(!s.IsAutoHeight && s.BubbleWidth > 400 && s.BubbleHeight >= 278, $"manual resize persists in bubble units ({s.BubbleWidth}×{s.BubbleHeight})");
        s.Motion = MotionChoice.Reduced;
        floating.Rebuild();
        await Pump(host, 9);
        var dismissals = 0;
        floating.Dismiss(true, () => dismissals++);
        floating.Present(ViewChoice.Capsule, null, null, false);
        await Pump(host,12);
        check(floating.IsOpen && dismissals == 0, "an interrupted dismissal cannot hide the replacement");
        floating.Dismiss(true, () => dismissals++);
        s.Palette = PaletteChoice.Peach;
        floating.Rebuild();
        await Pump(host,12);
        check(!floating.IsVisible && dismissals == 1, "a color change while fading out cannot leave a transparent window behind");
        check(!floating.IsVisible && native.Position == chatPosition && native.ClientSize == chatSize,
            "folding, dragging and resizing never mutate the main chat placement");
        check(Shortcuts.Parse("Ctrl+Shift+B")?.Key == Key.B && Shortcuts.Parse("Command+Alt+b")?.Modifiers == (KeyModifiers.Meta | KeyModifiers.Alt) &&
            Shortcuts.Parse("Ctrl+Ctrl+B") is null && Shortcuts.Parse("b") is null && Shortcuts.Parse("Ctrl+Shift") is null && Shortcuts.Parse("Meta+12") is null,
            "custom shortcuts require a complete unambiguous chord");
    }
}
