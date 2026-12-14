using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Proof;

/// <summary>Real window manager and compositor, synthetic controls only. No desktop capture, input or focus requests.</summary>
internal static class NativeChecks
{
    public static void Run(Action<bool,string> check)
    {
        if (OperatingSystem.IsLinux() && (Environment.GetEnvironmentVariable("CHATLET_TEST_XVFB") != "isolated" ||
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))))
            throw new InvalidOperationException("Run this probe in an isolated Xvfb display.");
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        var probe = Shell();
        try
        {
            check(probe.Screens.ScreenCount > 0, "the native desktop reports a work area");
            foreach (var screen in probe.Screens.All) RunDisplay(Desktop.For(probe.Screens, screen.WorkingArea.Center), check);
        }
        finally { probe.Close(); }
    }

    private static Window Shell() => new()
    {
        ShowActivated = false, ShowInTaskbar = false, WindowDecorations = WindowDecorations.None,
        WindowStartupLocation = WindowStartupLocation.Manual, SizeToContent = SizeToContent.Manual,
        CanResize = false, TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
        Background = Brushes.Transparent, Opacity = 0, IsHitTestVisible = false
    };

    private static void RunDisplay(Desktop screen, Action<bool,string> check)
    {
        var window = Shell();
        var kit = new Kit(false, PaletteChoice.Mint, MotionChoice.Full);
        var sheet = new FloatingStage(window);
        sheet.Style(kit, true);
        var bubble = new Border { Background = kit.Paper };
        var capsule = new Border { Background = kit.Tint };
        sheet.Bind(bubble, capsule);
        var large = screen.Fit(new Size(386, 322), 22);
        var small = screen.Fit(new Size(164, 42), 22);
        var home = screen.TravelFor(large, 22).At(1, 1);
        var initial = new SurfaceFrame(home, large, 19, 1, 0);
        var folded = new SurfaceFrame(screen.Resize(home, large, small, 22), small, 21, .96, 1);
        bool Matches(SurfaceFrame frame) =>
            Math.Abs(window.ClientSize.Width - frame.Size.Width - 26) * screen.Scale <= 1.5 &&
            Math.Abs(window.ClientSize.Height - frame.Size.Height - 26) * screen.Scale <= 1.5 &&
            Math.Abs(window.Position.X + screen.Px(13) - frame.Position.X) <= 2 &&
            Math.Abs(window.Position.Y + screen.Px(13) - frame.Position.Y) <= 2;
        try
        {
            sheet.Place(screen, initial);
            window.Show();
            Pump(165);
            check(window.IsVisible && window.TryGetPlatformHandle() is not null && Matches(initial),
                $"initial paper and shadow fit the native work area ({screen.Work} at {screen.Scale}, {window.Position}, {window.ClientSize})");
            var completions = 0;
            sheet.To(screen, folded, MotionChoice.Full, 190, () => completions++);
            check(sheet.Moving && !bubble.IsHitTestVisible && capsule.IsHitTestVisible, "only the destination accepts input during a fold");
            Pump(50);
            var interrupted = sheet.Painted;
            var ended = completions;
            sheet.To(screen, initial, MotionChoice.Full, 135, () => completions++);
            check(sheet.Painted == interrupted, "a reversal begins at the last painted frame");
            Pump(285);
            check(completions == ended + 1 && !sheet.Moving && sheet.Painted == initial && Matches(initial),
                "a superseded animation cannot complete over the restored bubble");
            var time = Stopwatch.StartNew();
            sheet.To(screen, folded, MotionChoice.Full, 150, () => completions++);
            Pump(310);
            check(!sheet.Moving && sheet.Painted == folded && Matches(folded) && window.ClientSize.Width <= 192 && window.ClientSize.Height <= 70,
                $"no full-size transparent native hit area remains after folding ({window.Position}, {window.ClientSize}, sampled at {time.ElapsedMilliseconds} ms)");
            sheet.To(screen, initial, MotionChoice.Reduced, 480);
            check(sheet.Painted.Size == large && sheet.Painted.Position == initial.Position, "reduced motion changes opacity only");
            Pump(210);
            sheet.To(screen, folded, MotionChoice.Off, 420);
            check(!sheet.Moving && sheet.Painted == folded, "motion off settles synchronously");
            Pump(90);
            check(Matches(folded), "the folded native geometry also settles without animation");
            sheet.To(screen, initial, MotionChoice.Full, 320, () => completions++);
            sheet.Cancel();
            window.Hide();
            var before = completions;
            Pump(80);
            check(!sheet.Moving && !window.IsVisible && completions == before, "closing the stage releases queued animation work");
        }
        finally { sheet.Cancel(); window.Close(); }
    }

    private static void Pump(int milliseconds)
    {
        using var finish = new CancellationTokenSource(TimeSpan.FromMilliseconds(milliseconds));
        Dispatcher.UIThread.MainLoop(finish.Token);
    }
}
