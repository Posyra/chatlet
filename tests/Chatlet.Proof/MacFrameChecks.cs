using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;
using Avalonia.Platform;
using Avalonia.Threading;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Proof;

/// <summary>Quartz samples only this process's synthetic window. No desktop or other windows are included.</summary>
internal static class MacFrameChecks
{
    public static void Run(Action<bool, string> check)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        // Match the host's accessory process and avoid spawning a separate Stage Manager task.
        AppBuilder.Configure<Application>().UsePlatformDetect().With(new MacOSPlatformOptions
        {
            ShowInDock = false, DisableDefaultApplicationMenuItems = true
        }).SetupWithoutStarting();
        var window = new Window
        {
            ShowActivated = false, ShowInTaskbar = false, Topmost = true, WindowDecorations = WindowDecorations.None,
            WindowStartupLocation = WindowStartupLocation.Manual, SizeToContent = SizeToContent.Manual,
            CanResize = false, TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent, IsHitTestVisible = false
        };
        var screen = Desktop.For(window.Screens, window.Screens.Primary!.WorkingArea.Center);
        var stage = new FloatingStage(window);
        stage.Style(new Kit(false, PaletteChoice.Mint, MotionChoice.Full), true);
        var capsule = new Border
        {
            Background = Brushes.LightSeaGreen, Child = new Border
            {
                Background = Brushes.Magenta, CornerRadius = new CornerRadius(7), Width = 22, Height = 14,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        stage.Bind(null, capsule);
        var large = screen.Fit(new Size(332, 212), 32);
        var small = screen.Fit(new Size(140, 42), 32);
        var left = Environment.GetEnvironmentVariable("CHATLET_PROBE_LEFT") == "1";
        var origin = screen.TravelFor(large, 32).At(left ? 0 : 1, 1);
        var bubble = new SurfaceFrame(origin, large, 18, 1, 0);
        var pill = new SurfaceFrame(screen.Resize(origin, large, small, 32), small, 21, 1, 1);
        var area = new PixelRect(origin.X - 16, origin.Y - 16, (int)large.Width + 32, (int)large.Height + 32);
        var mac = window.TryGetPlatformHandle() as IMacOSTopLevelPlatformHandle ?? throw new InvalidOperationException();
        Set(mac.NSWindow, Selector("setIgnoresMouseEvents:"), 1);
        using var cancellation = new CancellationTokenSource();
        Task<List<Sample>>? probe = null;
        try
        {
            stage.Place(screen, pill);
            window.Show();
            Pump(200);
            var windowNumber = checked((uint)Read(mac.NSWindow, Selector("windowNumber")));
            if (windowNumber == 0) throw new InvalidOperationException("The sample window must have its own Quartz ID.");
            var inconsistent = 0;
            var moves = 0;
            // AppKit may coalesce an atomic move/resize into only a resize event.
            // Verify real coordinates at both endpoints even without a move event.
            var settled = 0;
            var layer = Read(mac.NSView, Selector("layer"));
            var drawableSize = Selector("drawableSize");
            var metal = layer != 0 && Responds(layer, Selector("respondsToSelector:"), drawableSize) != 0;
            var checkedDrawables = 0;
            var oldBuffers = 0;
            void CheckDrawable()
            {
                if (!metal) return;
                // A stale drawable gets stretched into the new frame even when all
                // the logical positions and sizes agree. Inspect it before yielding.
                var physical = ReadSize(layer, drawableSize);
                var scale = ReadAlpha(mac.NSWindow, Selector("backingScaleFactor"));
                if (Math.Abs(physical.Width - window.ClientSize.Width * scale) > 1 ||
                    Math.Abs(physical.Height - window.ClientSize.Height * scale) > 1) oldBuffers++;
                checkedDrawables++;
            }

            void CheckOrigin(PixelPoint point)
            {
                moves++;
                var offset = ((Canvas)window.Content!).Children.Single().RenderTransform!.Value;
                var x = Math.Abs(point.X + offset.M31 - stage.Painted.Position.X);
                var y = Math.Abs(point.Y + offset.M32 - stage.Painted.Position.Y);
                if (x > 1 || y > 1) inconsistent++;
            }
            window.PositionChanged += (_, e) => CheckOrigin(e.Point);
            var time = Stopwatch.StartNew();
            probe = Task.Run(() => Observe(windowNumber, area, time, cancellation.Token));
            Pump(100);
            var turns = int.TryParse(Environment.GetEnvironmentVariable("CHATLET_PROBE_CYCLES"), out var count) ? Math.Clamp(count, 2, 40) : 6;
            using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(turns * 3 + 4));
            var n = 0;
            void Toggle()
            {
                if (n >= turns * 2) { finish.Cancel(); return; }
                var expand = n++ % 2 == 0;
                if (expand)
                {
                    var content = new StackPanel();
                    for (var i = 0; i < 22; i++) content.Children.Add(new TextBlock { Text = $"Chatlet     {i}", Margin = new Thickness(12, 4) });
                    stage.Bind(new Border { Background = Brushes.AliceBlue, Child = content }, capsule);
                }
                stage.To(screen, expand ? bubble : pill, MotionChoice.Full, 187, () =>
                {
                    if (!expand) stage.Bind(null, capsule);
                    CheckDrawable();
                    var expected = expand ? bubble : pill;
                    if (window.Position == new PixelPoint(expected.Position.X - 13, expected.Position.Y - 13) &&
                        window.ClientSize == new Size(expected.Size.Width + 26, expected.Size.Height + 26)) settled++;
                    CheckOrigin(window.Position);
                    DispatcherTimer.RunOnce(Toggle, TimeSpan.FromMilliseconds(60), DispatcherPriority.Input);
                });
                CheckOrigin(window.Position);
                CheckDrawable();
                if (expand && n % 4 == 1) Thread.Sleep(23); // Simulate an expensive input callback.
            }
            Dispatcher.UIThread.Post(Toggle, DispatcherPriority.Input);
            Dispatcher.UIThread.MainLoop(finish.Token);
            cancellation.Cancel();
            var samples = probe.GetAwaiter().GetResult();
            var painted = samples.Where(s => s.Box.Width > 0).ToList();
            var misplaced = painted.Where(s => Math.Abs(left ? s.Box.X - 16 : s.Box.Right - area.Width + 16) > 2 ||
                Math.Abs(s.Box.Bottom - area.Height + 16) > 2).ToList();
            if (Environment.GetEnvironmentVariable("CHATLET_PROBE_TRACE") == "1")
                foreach (var s in samples.DistinctUntilChangedByBox()) Console.WriteLine($"frame {s.Time} ms: {s.Box}");
            check(moves >= turns * 4 && inconsistent == 0 && settled == turns * 2,
                $"every native move and resize sees the matching visual offset (checks={moves}, stale={inconsistent}, settled={settled}/{turns * 2})");
            if (metal) check(checkedDrawables == turns * 4 && oldBuffers == 0,
                $"Metal drawable matches the native client before returning to AppKit (checks={checkedDrawables}, stale={oldBuffers})");
            check(painted.Any(s => s.Box.Width is >= 137 and <= 142) && painted.Any(s => s.Box.Width >= 329) &&
                painted.Select(s => s.Box.Width).Distinct().Count() > 9, $"Quartz observed both settled surfaces and the zoom ({painted.Count} samples)");
            check(painted.Count > 0 && misplaced.Count == 0 && samples.Count == painted.Count,
                $"bottom-{(left ? "left" : "right")} anchor remains painted across {turns} expansions and folds (offset={misplaced.Count}, blank={samples.Count - painted.Count})");
            var marked = painted.Where(s => s.Marker.Width >= 10).ToArray();
            var shifted = marked.Count(s => Math.Abs(s.Box.Center.X - s.Marker.Center.X) > 2 ||
                Math.Abs(s.Box.Center.Y - s.Marker.Center.Y) > 2);
            check(marked.Length > turns && shifted == 0, $"capsule artwork stays centered (samples={marked.Length}, shifted={shifted})");
            VerifyHandoff(window, stage, screen, area, bubble, windowNumber, check);
            var ghosts = 0;
            var openingFrames = 0;
            for (var i = 0; i < 5; ++i)
            {
                window.Hide();
                Pump(24);
                var target = i % 2 == 0 ? bubble : pill;
                stage.Bind(new Border { Background = Brushes.AliceBlue }, capsule);
                var first = target.Inset(screen, .81, null);
                stage.Prepare(screen, first, target);
                using var test = new CancellationTokenSource();
                window.Show();
                var reopened = checked((uint)Read(mac.NSWindow, Selector("windowNumber")));
                if (reopened == 0) throw new InvalidOperationException("No Quartz ID for the reopened window.");
                var observing = Task.Run(() => Observe(reopened, area, time, test.Token));
                Pump(110);
                test.Cancel();
                var opening = observing.GetAwaiter().GetResult();
                openingFrames += opening.Count;
                ghosts += opening.Count(s => s.Box.Width > 0);
                stage.To(screen, target, MotionChoice.Full, 75, initial: first);
                PumpUntil(() => !stage.Moving, 720);
                Pump(44);
            }
            check(openingFrames > 0 && ghosts == 0, $"a reopened native sheet never exposes a stale page before entry ({ghosts}/{openingFrames} stale samples)");
        }
        finally
        {
            cancellation.Cancel();
            probe?.GetAwaiter().GetResult();
            stage.Cancel();
            window.Close();
        }
    }

    private static void VerifyHandoff(Window window, FloatingStage stage, Desktop screen, PixelRect area,
        SurfaceFrame bubble, uint windowNumber, Action<bool, string> check)
    {
        // A smaller bright bubble and a larger bright native surface share a central
        // sample. Read only the two owned window IDs, including the final exchange.
        var host = new Window
        {
            ShowActivated = false, ShowInTaskbar = false, WindowDecorations = WindowDecorations.None,
            WindowStartupLocation = WindowStartupLocation.Manual, Position = bubble.Position,
            Width = bubble.Size.Width, Height = bubble.Size.Height, IsHitTestVisible = false,
            Background = Brushes.White, Content = new Border { Background = Brushes.WhiteSmoke }
        };
        var peer = host.TryGetPlatformHandle() as IMacOSTopLevelPlatformHandle ?? throw new InvalidOperationException();
        Set(peer.NSWindow, Selector("setIgnoresMouseEvents:"), 1);
        using var transition = new HostTransition(host);
        var alpha = Selector("alphaValue");
        var behavior = Selector("animationBehavior");
        var original = Read(peer.NSWindow, behavior);
        var opacity = ReadAlpha(peer.NSWindow, alpha);
        var small = bubble with { Size = new Size(196, 108), Position = new PixelPoint(bubble.Position.X + 68, bubble.Position.Y + 52) };
        try
        {
            stage.Bind(new Border { Background = Brushes.AliceBlue }, null);
            stage.Place(screen, small);
            Pump(100);
            var turns = 4;
            var samples = 0;
            var incomplete = 0;
            var restores = 0;
            var snapshots = 0;
            for (var i = 0; i < turns; i++)
            {
                transition.Mask();
                host.Show();
                var owner = window.TryGetPlatformHandle() as IMacOSTopLevelPlatformHandle ?? throw new InvalidOperationException();
                var liveNumber = checked((uint)Read(owner.NSWindow, Selector("windowNumber")));
                if (liveNumber == 0) throw new InvalidOperationException("A visible probe window is required.");
                var number = checked((uint)Read(peer.NSWindow, Selector("windowNumber")));
                if (number == 0 || number == liveNumber) throw new InvalidOperationException("A second probe window is required.");
                var covered = ReadAlpha(peer.NSWindow, alpha) == 0 && Read(peer.NSWindow, behavior) == 2;
                var preview = FullPreview.Plan(host, MotionChoice.Full) ?? throw new InvalidOperationException("No planned preview.");
                stage.BindFull(preview);
                var watch = Stopwatch.StartNew();
                using var stop = new CancellationTokenSource();
                var frames = Task.Run(() => Observe(liveNumber, area, watch, stop.Token, number));
                var zoomed = 0L;
                var live = 0L;
                transition.PreparePreview(preview);
                stage.To(screen, preview.Frame, MotionChoice.Full, 230, () =>
                {
                    zoomed = watch.ElapsedMilliseconds;
                    if (preview.Visual.Source is not null) snapshots++;
                    transition.Reveal(() =>
                    {
                        live = watch.ElapsedMilliseconds;
                        stage.To(screen, preview.Frame with { Alpha = 0 }, MotionChoice.Full, 58,
                            () => { window.Hide(); stage.BindFull(null); }, retiring: true);
                    });
                }, retiring: true);
                PumpUntil(() => !window.IsVisible, 1400);
                Pump(52);
                stop.Cancel();
                var seen = frames.GetAwaiter().GetResult();
                samples += seen.Count;
                incomplete += seen.Count(f => f.Alpha < 225 || f.Light < 180);
                if (Environment.GetEnvironmentVariable("CHATLET_PROBE_TRACE") == "1")
                {
                    foreach (var f in seen.Where(f => f.Alpha < 225 || f.Light < 180))
                        Console.WriteLine($"incomplete {i} at {f.Time}ms box={f.Box} alpha={f.Alpha} light={f.Light}");
                    Console.WriteLine($"handoff {i} {watch.ElapsedMilliseconds}ms zoom={zoomed} live={live} same={liveNumber == windowNumber} frames={seen.Count} masked={covered} outgoing={window.IsVisible} live={host.IsVisible} alpha={ReadAlpha(peer.NSWindow, alpha):F2}/{opacity:F2} behavior={Read(peer.NSWindow, behavior)}/{original} released={preview.Visual.Source is null}");
                }
                if (covered && !window.IsVisible && host.IsVisible && preview.Visual.Source is null &&
                    ReadAlpha(peer.NSWindow, alpha) == opacity && Read(peer.NSWindow, behavior) == original) restores++;
                var reverse = FullPreview.Capture(host, MotionChoice.Full) ?? throw new InvalidOperationException("No reverse preview.");
                stage.BindFull(reverse);
                stage.Prepare(screen, reverse.Frame, small);
                window.Show();
                stage.To(screen, small, MotionChoice.Full, 140, () => stage.BindFull(null), reverse.Frame);
                transition.LeaveAfterPaint(window, host.Hide);
                PumpUntil(() => !stage.Moving && !host.IsVisible, 1000);
                Pump(42);
            }
            check(restores == turns && snapshots == turns, $"native cover and animation settings restored after each full zoom ({restores}/{turns}, previews={snapshots})");
            check(samples > turns * 5 && incomplete == 0, $"no blank or dark central frame across both native surfaces (samples={samples}, incomplete={incomplete})");
        }
        finally { transition.Reset(); stage.Cancel(); stage.BindFull(null); host.Close(); }
    }

    private static IEnumerable<Sample> DistinctUntilChangedByBox(this IEnumerable<Sample> samples)
    {
        PixelRect? previous = null;
        foreach (var sample in samples)
        {
            if (previous == sample.Box) continue;
            previous = sample.Box;
            yield return sample;
        }
    }

    private static void PumpUntil(Func<bool> ready, int budget)
    {
        var watch = Stopwatch.StartNew();
        while (!ready() && watch.ElapsedMilliseconds < budget) Pump(24);
    }

    private static void Pump(int duration)
    {
        using var done = new CancellationTokenSource(duration);
        Dispatcher.UIThread.MainLoop(done.Token);
    }

    private readonly record struct Sample(long Time, PixelRect Box, PixelRect Marker, byte Alpha, byte Light);
    private static List<Sample> Observe(uint number, PixelRect area, Stopwatch clock, CancellationToken token, uint other = 0)
    {
        if (number == 0) throw new InvalidOperationException("Only owned windows may be sampled.");
        var frames = new List<Sample>();
        var data = GC.AllocateArray<byte>(area.Width * area.Height * 4, pinned: true);
        var colors = CGColorSpaceCreateDeviceRGB();
        var context = CGBitmapContextCreate(Marshal.UnsafeAddrOfPinnedArrayElement(data, 0), area.Width, area.Height, 8, area.Width * 4, colors, 0x2002);
        CGColorSpaceRelease(colors);
        if (context == 0) throw new InvalidOperationException();
        var ids = other == 0 ? 0 : CFArrayCreate(0, [(nint)number, (nint)other], 2, 0);
        try
        {
            while (!token.IsCancellationRequested)
            {
                const uint includingOnlyThisWindow = 1 << 3;
                var region = new Rectangle(area.X, area.Y, area.Width, area.Height);
                var image = ids == 0 ? CGWindowListCreateImage(region, includingOnlyThisWindow, number, 17)
                    : CGWindowListCreateImageFromArray(region, ids, 17);
                if (image == 0) { Thread.Sleep(3); continue; }
                try
                {
                    var sample = new Rectangle(0, 0, area.Width, area.Height);
                    CGContextClearRect(context, sample);
                    CGContextDrawImage(context, sample, image);
                    var left = area.Width;
                    var top = area.Height;
                    var right = -1;
                    var bottom = -1;
                    var l = area.Width;
                    var t = area.Height;
                    var r = -1;
                    var b = -1;
                    for (var y = 0; y < area.Height; ++y)
                    for (var x = 0; x < area.Width; ++x)
                    {
                        var index = (y * area.Width + x) * 4;
                        if (data[index + 3] < 180) continue;
                        if (data[index] > 185 && data[index + 1] < 95 && data[index + 2] > 185)
                        {
                            l = Math.Min(l, x); t = Math.Min(t, y); r = Math.Max(r, x); b = Math.Max(b, y);
                        }
                        left = Math.Min(x, left);
                        top = Math.Min(y, top);
                        right = Math.Max(x, right);
                        bottom = Math.Max(y, bottom);
                    }
                    var center = (area.Height / 2 * area.Width + area.Width / 2) * 4;
                    frames.Add(new(clock.ElapsedMilliseconds, right < 0 ? default : new(left, top, right - left + 1, bottom - top + 1),
                        r < 0 ? default : new(l, t, r - l + 1, b - t + 1), data[center + 3], data[center + 1]));
                }
                finally { CGImageRelease(image); }
                Thread.Sleep(3);
            }
        }
        finally { if (ids != 0) CFRelease(ids); CGContextRelease(context); GC.KeepAlive(data); }
        return frames;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativeSize(double Width, double Height);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern byte Responds(nint receiver, nint selector, nint method);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern NativeSize ReadSize(nint receiver, nint selector);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rectangle(double X, double Y, double Width, double Height);
    private const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern nint Selector(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Read(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void Set(nint receiver, nint selector, nint value);
    private const string Core = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    [DllImport(Core)] private static extern nint CFArrayCreate(nint allocator, nint[] ids, nint count, nint callbacks);
    [DllImport(Core)] private static extern void CFRelease(nint value);
    [DllImport(Graphics)] private static extern nint CGWindowListCreateImageFromArray(Rectangle region, nint windows, uint options);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern double ReadAlpha(nint window, nint selector);
    [DllImport(Graphics)] private static extern nint CGWindowListCreateImage(Rectangle region, uint options, uint window, uint imageOptions);
    [DllImport(Graphics)] private static extern void CGImageRelease(nint image);
    [DllImport(Graphics)] private static extern nint CGColorSpaceCreateDeviceRGB();
    [DllImport(Graphics)] private static extern void CGColorSpaceRelease(nint colors);
    [DllImport(Graphics)] private static extern nint CGBitmapContextCreate(nint data, nint width, nint height, nint bits, nint stride, nint colors, uint info);
    [DllImport(Graphics)] private static extern void CGContextClearRect(nint context, Rectangle rect);
    [DllImport(Graphics)] private static extern void CGContextDrawImage(nint context, Rectangle rect, nint image);
    [DllImport(Graphics)] private static extern void CGContextRelease(nint context);
}
