using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Media;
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

    // Place a high-contrast chip at the extreme lower right. A logical-to-physical
    // source rectangle mistake can clip this corner while all window bounds still pass.
    private static bool PreviewHasCorner(double scale)
    {
        var input = new RenderTargetBitmap(PixelSize.FromSize(new Size(200, 120), scale), new Vector(96 * scale, 96 * scale));
        using (var g = input.CreateDrawingContext())
        {
            g.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 200, 120));
            g.DrawRectangle(Brushes.White, null, new Rect(184, 108, 16, 12));
        }
        using var source = new FullPreview(input, default, new Size(200, 120));
        source.Visual.Measure(new Size(200, 120));
        source.Visual.Arrange(new Rect(0, 0, 200, 120));
        using var result = new RenderTargetBitmap(new PixelSize(200, 120), new Vector(96, 96));
        result.Render(source.Visual);
        var pixels = GC.AllocateArray<byte>(200 * 120 * 4, pinned: true);
        result.CopyPixels(new PixelRect(0, 0, 200, 120), Marshal.UnsafeAddrOfPinnedArrayElement(pixels, 0), pixels.Length, 800);
        return pixels[(116 * 200 + 195) * 4] > 230 && pixels[(100 * 200 + 169) * 4] < 25;
    }

    private static async Task ZoomAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        foreach (var scale in new[] { .8, 1d, 1.12, 1.25, 1.5, 2d })
            check(PreviewHasCorner(scale), $"the full-chat snapshot preserves the bottom right at {scale:P0} backing scale");
        var clock = new SampleClock();
        var target = new Window { Width = 720, Height = 510, Position = new(125, 102), WindowDecorations = WindowDecorations.None,
            Background = Brushes.White, Content = new TextBlock { Text = "Full view", FontSize = 29 } };
        var compact = new Window { WindowDecorations = WindowDecorations.None };
        var bubble = new Border { Background = Brushes.LightBlue };
        var stage = new FloatingStage(compact, clock);
        var desktop = new Desktop(new(0, 0, 1440, 900), 1);
        var start = new SurfaceFrame(new(245, 194), new(428, 330), 18, 1, 0);
        try
        {
            target.Show();
            stage.Style(new Kit(false, PaletteChoice.Mint, MotionChoice.Full), true);
            stage.Bind(bubble, null);
            stage.Place(desktop, start);
            compact.Show();
            await Pump(host, 5);
            check(FullPreview.Capture(target, MotionChoice.Reduced) is null, "reduced motion never renders a transition image");
            using var transition = new HostTransition(target);
            transition.Mask();
            var preview = FullPreview.Capture(target, MotionChoice.Full) ?? throw new InvalidOperationException("No covered full-window preview");
            check(target.Opacity == 0 && preview.Visual.Width == target.ClientSize.Width && preview.Visual.Height == target.ClientSize.Height,
                "a covered full switch preserves the exact client dimensions under its opacity lease");
            var revealed = false;
            transition.Reveal(() => revealed = target.Opacity == 1 && target.IsVisible);
            check(!revealed && target.Opacity == 1, "the live host becomes visible before retiring its cover");
            await Wait(host, () => revealed, "a committed live target frame");
            var stray = false;
            transition.LeaveAfterPaint(compact, () => stray = true);
            transition.Reset();
            await Pump(host, 3);
            check(!stray, "a reversed handoff cancels the obsolete hide even if a render callback was already queued");
            check(preview.Fits(desktop, start) && !preview.Fits(new Desktop(new(1600, 0, 1600, 900), 1), start),
                "shared zoom has a bounded single-display workspace");
            clock.Freeze();
            stage.BindFull(preview);
            stage.To(desktop, preview.Frame, MotionChoice.Full, 300);
            clock.Step(56);
            await Wait(host, () => stage.Painted.Full is > .4 and < .55, "shared zoom frame");
            check(preview.Visual is { Opacity: > 0 and < 1, RenderTransform: ScaleTransform { ScaleX: < .94 } } &&
                bubble is { Opacity: > 0 and < 1, RenderTransform: ScaleTransform { ScaleX: > 1.1 } },
                "the actual host preview and live bubble zoom in the same moving frame");
            Save((Control)compact.Content!, output, "zoom-middle");
            var from = stage.Painted;
            stage.To(desktop, start, MotionChoice.Full, 250);
            check(stage.Painted == from, "reversing the shared zoom preserves the on-screen frame");
            clock.Step(260);
            await Wait(host, () => !stage.Moving, "return to bubble");
            stage.BindFull(null);
            check(preview.Visual.Source is null && preview.Visual.Parent is null && target.ClientSize == new Size(720, 510),
                "a completed zoom releases its snapshot and never resizes the full window");
        }
        finally { stage.Cancel(); stage.BindFull(null); compact.Close(); target.Close(); }
    }

    private static async Task VerifyDockAsync(IModTestContext host, Action<bool, string> check)
    {
        var window = new Window { WindowDecorations = WindowDecorations.None, WindowStartupLocation = WindowStartupLocation.Manual };
        var time = new SampleClock();
        var stage = new FloatingStage(window, time);
        stage.Style(new Kit(false, PaletteChoice.Sky, MotionChoice.Full), true);
        var pill = new Border();
        var bubble = new Border();
        stage.Bind(bubble, pill);
        time.Freeze();
        var sheet = ((Canvas)window.Content!).Children.Single();
        try
        {
            foreach (var scale in new[] { .8, 1d, 1.12, 1.25, 1.5, 2d })
            {
                var display = new Desktop(new(-1920, -240, 1920, 1080), scale);
                var aligned = true;
                void CheckOffset(PixelPoint origin)
                {
                    var offset = sheet.RenderTransform!.Value;
                    aligned &= Math.Abs(origin.X + display.Px(offset.M31) - stage.Painted.Position.X) <= 1 &&
                        Math.Abs(origin.Y + display.Px(offset.M32) - stage.Painted.Position.Y) <= 1;
                }
                void Moved(object? sender, PixelPointEventArgs e) => CheckOffset(e.Point);
                window.PositionChanged += Moved;
                foreach (var corner in new[] { (0, 0), (0, 1), (1, 0), (1, 1) })
                {
                    var size = new Size(164, 42);
                    var large = new Size(421, 330);
                    var at = display.TravelFor(size, 18).At(corner.Item1, corner.Item2);
                    var folded = new SurfaceFrame(at, size, 21, 1, 1);
                    var wide = new SurfaceFrame(display.Resize(at, size, large, 18), large, 19, 1, 0);
                    stage.Place(display, folded);
                    if (!window.IsVisible) window.Show();
                    stage.To(display, wide, MotionChoice.Full, 210);
                    CheckOffset(window.Position);
                    aligned &= bubble.Opacity == 0 && pill.Opacity == 1;
                    time.Step(37);
                    await Pump(host, 2);
                    CheckOffset(window.Position);
                    stage.To(display, folded, MotionChoice.Full, 170);
                    stage.Finish();
                    CheckOffset(window.Position);
                    aligned &= stage.Painted == folded && window.Width == size.Width + 26;
                }
                window.PositionChanged -= Moved;
                check(aligned, $"all four corners preserve the visual origin across expansion, reversal and a negative display origin at {scale:P0}");
            }
        }
        finally { stage.Cancel(); window.Close(); }
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var hidden = new Border { IsVisible = false };
        var prepared = false;
        hidden.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.IsVisibleProperty && hidden.IsVisible)
                prepared = hidden.Opacity is > 0 and < 1 && hidden.RenderTransform?.Value.IsIdentity == false;
        };
        new Ui.Motion(MotionChoice.Full).Present(hidden, true);
        check(prepared, "a hidden panel is primed before the first visible frame, even off-tree");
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
            var paper = stage.Painted;
            var lastSize = sample.ClientSize;
            var lastPoint = sample.Position;
            stage.To(screen, paper.Inset(screen, .83, null), MotionChoice.Full, 120, retiring: true);
            check(control.Width == 384 && control.Height == 318 && stage.Painted == paper,
                "exit preserves the last wrap width and live viewport before the first zoom frame");
            stage.Finish();
            check(sample.ClientSize == lastSize && sample.Position == lastPoint && stage.Painted.Alpha == 0 &&
                control.Width == 384 && control.Height == 318, "retiring the window never flashes a smaller rewrapped native surface");
        }
        finally { sample.Close(); }
        await VerifyDockAsync(host, check);
        await ZoomAsync(host, output, check);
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
        check(floating.GetVisualDescendants().OfType<BubbleView>().Single().RenderTransform is ScaleTransform { ScaleX: > .25 and < .86 } &&
            Find<Control>(floating, "Capsule")!.RenderTransform is ScaleTransform { ScaleX: > 1.15 },
            "a fold decreases the whole bubble scale as the capsule settles to natural size");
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
        check(floating.Position == moved, "a bubble opened first folds to its upper-left corner, even in the lower half of the screen");
        var capsule = Find<Control>(floating,"CapsuleGrip")!;
        var center = capsule.TranslatePoint(new Point(49,18), floating)!.Value;
        floating.MouseMove(center);
        floating.MouseDown(center, MouseButton.Left);
        floating.MouseUp(center,MouseButton.Left);
        check(fired.LastOrDefault() == Intent.Expand, "a capsule click, unlike dragging, requests expansion");
        s.Motion = MotionChoice.Off;
        floating.Present(ViewChoice.Bubble, null, null, true);
        await Pump(host,15);
        check(floating.Position == moved && floating.ClientSize == expanded && root.Input.Draft.Text == "unsent draft" &&
            Find<ChatTextEditor>(floating,"Editor") is { } renewed && renewed != editor, $"reopen restores current history and draft in a new editor with animations disabled · {floating.ClientSize} vs {expanded} at {floating.Position}");
        Save((Control)floating.Content!, output, "stage-after", 2);
        var resize = Find<Control>(floating, "Resize")!;
        var r = resize.TranslatePoint(new Point(8,8), floating)!.Value;
        floating.MouseMove(r); floating.MouseDown(r, MouseButton.Left);
        floating.MouseMove(r + new Point(82,72), RawInputModifiers.LeftMouseButton);
        floating.MouseUp(r + new Point(82,72), MouseButton.Left);
        await Pump(host);
        check(!s.IsAutoHeight && s.BubbleWidth > 400 && s.BubbleHeight >= 278, $"manual resize persists in bubble units ({s.BubbleWidth}×{s.BubbleHeight})");
        var resized = floating.Position;
        floating.Present(ViewChoice.Capsule, AnchorChoice.BottomRight, null, false);
        var launcher = floating.Position;
        floating.Present(ViewChoice.Bubble, null, null, true);
        var openedAt = floating.Position;
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        floating.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left, KeyModifiers = primary | KeyModifiers.Alt });
        var nudged = floating.Position;
        floating.Present(ViewChoice.Capsule, null, null, false);
        check(launcher != resized && launcher != openedAt && nudged != openedAt && floating.Position == launcher,
            "moving the expanded sheet preserves the original bottom-right capsule position");
        floating.Present(ViewChoice.Bubble, null, null, true);
        check(floating.Position == nudged, "re-expansion restores the last bubble position independently");
        floating.Present(ViewChoice.Capsule, null, null, false);
        floating.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left, KeyModifiers = primary | KeyModifiers.Alt });
        var shifted = floating.Position;
        floating.Present(ViewChoice.Bubble, null, null, true);
        floating.Present(ViewChoice.Capsule, null, null, false);
        check(shifted != launcher && floating.Position == shifted, "moving the capsule changes the return point immediately");
        floating.Present(ViewChoice.Bubble, null, null, true);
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
