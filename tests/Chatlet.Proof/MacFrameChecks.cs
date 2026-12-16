using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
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
        var capsule = new Border { Background = Brushes.LightSeaGreen };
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
            window.PositionChanged += (_, e) =>
            {
                moves++;
                var offset = ((Canvas)window.Content!).Children.Single().RenderTransform!.Value;
                var x = Math.Abs(e.Point.X + offset.M31 - stage.Painted.Position.X);
                var y = Math.Abs(e.Point.Y + offset.M32 - stage.Painted.Position.Y);
                if (x > 1 || y > 1) inconsistent++;
            };
            var time = Stopwatch.StartNew();
            probe = Task.Run(() => Observe(windowNumber, area, time, cancellation.Token));
            Pump(100);
            var turns = int.TryParse(Environment.GetEnvironmentVariable("CHATLET_PROBE_CYCLES"), out var count) ? Math.Clamp(count, 2, 40) : 6;
            using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(turns + 3));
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
                });
                if (expand && n % 4 == 1) Thread.Sleep(23); // Simulate an expensive input callback.
                DispatcherTimer.RunOnce(Toggle, TimeSpan.FromMilliseconds(268), DispatcherPriority.Input);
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
            check(moves > 0 && inconsistent == 0, $"every native move sees the matching visual offset (moves={moves}, stale={inconsistent})");
            check(painted.Any(s => s.Box.Width is >= 137 and <= 142) && painted.Any(s => s.Box.Width >= 329) &&
                painted.Select(s => s.Box.Width).Distinct().Count() > 9, $"Quartz observed both settled surfaces and the zoom ({painted.Count} samples)");
            check(painted.Count > 0 && misplaced.Count == 0 && samples.Count == painted.Count,
                $"bottom-{(left ? "left" : "right")} anchor remains painted across {turns} expansions and folds (offset={misplaced.Count}, blank={samples.Count - painted.Count})");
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
                Pump(74);
                test.Cancel();
                var opening = observing.GetAwaiter().GetResult();
                openingFrames += opening.Count;
                ghosts += opening.Count(s => s.Box.Width > 0);
                stage.To(screen, target, MotionChoice.Full, 75, initial: first);
                Pump(150);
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

    private static void Pump(int duration)
    {
        using var done = new CancellationTokenSource(duration);
        Dispatcher.UIThread.MainLoop(done.Token);
    }

    private readonly record struct Sample(long Time, PixelRect Box);
    private static List<Sample> Observe(uint number, PixelRect area, Stopwatch clock, CancellationToken token)
    {
        var frames = new List<Sample>();
        var data = GC.AllocateArray<byte>(area.Width * area.Height * 4, pinned: true);
        var colors = CGColorSpaceCreateDeviceRGB();
        var context = CGBitmapContextCreate(Marshal.UnsafeAddrOfPinnedArrayElement(data, 0), area.Width, area.Height, 8, area.Width * 4, colors, 0x2002);
        CGColorSpaceRelease(colors);
        if (context == 0) throw new InvalidOperationException();
        try
        {
            while (!token.IsCancellationRequested)
            {
                const uint includingOnlyThisWindow = 1 << 3;
                var image = CGWindowListCreateImage(new(area.X, area.Y, area.Width, area.Height), includingOnlyThisWindow, number, 17);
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
                    for (var y = 0; y < area.Height; ++y)
                    for (var x = 0; x < area.Width; ++x)
                    {
                        if (data[(y * area.Width + x) * 4 + 3] < 180) continue;
                        left = Math.Min(x, left);
                        top = Math.Min(y, top);
                        right = Math.Max(x, right);
                        bottom = Math.Max(y, bottom);
                    }
                    frames.Add(new(clock.ElapsedMilliseconds, right < 0 ? default : new(left, top, right - left + 1, bottom - top + 1)));
                }
                finally { CGImageRelease(image); }
                Thread.Sleep(3);
            }
        }
        finally { CGContextRelease(context); GC.KeepAlive(data); }
        return frames;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rectangle(double X, double Y, double Width, double Height);
    private const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC, EntryPoint = "sel_registerName")] private static extern nint Selector(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Read(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void Set(nint receiver, nint selector, nint value);
    [DllImport(Graphics)] private static extern nint CGWindowListCreateImage(Rectangle region, uint options, uint window, uint imageOptions);
    [DllImport(Graphics)] private static extern void CGImageRelease(nint image);
    [DllImport(Graphics)] private static extern nint CGColorSpaceCreateDeviceRGB();
    [DllImport(Graphics)] private static extern void CGColorSpaceRelease(nint colors);
    [DllImport(Graphics)] private static extern nint CGBitmapContextCreate(nint data, nint width, nint height, nint bits, nint stride, nint colors, uint info);
    [DllImport(Graphics)] private static extern void CGContextClearRect(nint context, Rectangle rect);
    [DllImport(Graphics)] private static extern void CGContextDrawImage(nint context, Rectangle rect, nint image);
    [DllImport(Graphics)] private static extern void CGContextRelease(nint context);
}
