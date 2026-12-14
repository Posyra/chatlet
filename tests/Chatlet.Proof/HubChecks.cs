using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Everywhere.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class HubChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var locale = LocaleManager.CurrentLocale;
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Proof");
        foreach (var english in new[] { true, false })
        {
            LocaleManager.CurrentLocale = english ? LocaleName.En : LocaleName.ZhHans;
            var s = new ChatletSettings { Theme = english ? ThemeChoice.Dark : ThemeChoice.Light };
            var opened = 0;
            using var session = new ChatSession(host.Services, s, _ => false, logger);
            session.Start();
            using var hub = new Hub(HostChecks.Id, session, () => opened++);
            var parent = new Window { Width = 1000, Height = 770, Content = hub, WindowDecorations = WindowDecorations.None };
            Button Button(string name) => Find<Button>(hub, name) ?? throw new InvalidOperationException(name);
            async Task Hit(string name)
            {
                Button(name).RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
                await Pump(host, 3);
            }
            try
            {
                parent.Show();
                await Pump(host, 18);
                Save(hub, output, "hub-" + s.Theme);
                var scroll = hub.GetVisualDescendants().OfType<ScrollViewer>().First();
                var scenes = Enum.GetValues<Scene>();
                check(scenes.All(sc => Button($"Scene.{sc}.{s.Choice(sc)}").IsTabStop) && scroll.Extent.Width <= hub.Bounds.Width,
                    $"{s.Theme} switch matrix has one keyboard target per scene (extent {scroll.Extent})");
                check(!Button("Framelet").IsEffectivelyEnabled && !Button("Insights").IsEffectivelyEnabled, "absent optional mods have no active entry points");
                await Hit("Scene.Screenshot.Capsule");
                check(s.ScreenshotView == ViewChoice.Capsule && s.SelectionView == ViewChoice.Bubble, "a scenario click edits only its corresponding native setting");
                RoutingChecks.KeyPress(Button("Scene.Screenshot.Capsule"), Key.Right);
                await Pump(host);
                check(s.ScreenshotView == ViewChoice.Full && Button("Scene.Screenshot.Full").IsTabStop, "arrow keys move through the scenario row");
                await Hit("Preset.Bubble");
                check(scenes.All(sc => s.Choice(sc) == ViewChoice.Bubble) && Button("Preset.Undo").IsEffectivelyEnabled, "the bubble preset has an explicit undo");
                await Hit("Preset.Undo");
                check(s.ScreenshotView == ViewChoice.Full && s.ResumeView == ViewChoice.Remember && !Button("Preset.Undo").IsEffectivelyEnabled, "undo restores custom scenario choices");
                await Hit("Preset.Read");
                s.FileView = ViewChoice.Capsule;
                await Pump(host);
                check(s.FrameletDraftView == ViewChoice.Bubble && s.FreshView == ViewChoice.Full && !Button("Preset.Undo").IsEffectivelyEnabled,
                    "a later change outside the workbench cannot be overwritten by preset undo");
                await Hit("Automatic");
                check(s.Resolve(Scene.Screenshot, false) == ViewChoice.Full && s.ScreenshotView == ViewChoice.Bubble, "pause preserves individual choices");
                await Hit("Swatch.Iris");
                await Hit("Motion.Off");
                await Hit("Edge.Fold");
                await Hit("Settings");
                check(s.Palette == PaletteChoice.Iris && s.Motion == MotionChoice.Off && s.Edge == EdgeChoice.Fold && opened == 1,
                    "accent, motion and docking update immediately and Settings delegates to the host");
                parent.Width = 354;
                await Pump(host, 10);
                Save(hub, output, "hub-narrow-" + s.Theme);
                check(Button("Scene.Screenshot.Full").Bounds.Width > 22 && Button("Scene.Screenshot.Remember").TranslatePoint(default, hub) is { X: > 210 and < 335 } &&
                    scroll.Extent.Width <= 354 && scroll.Extent.Height > 900, "a narrow workbench stacks without horizontal overflow");
            }
            finally
            {
                parent.Content = null;
                parent.Close();
            }
        }
        LocaleManager.CurrentLocale = locale;
    }

    public static bool Registered(IModTestContext host) => host.Services.GetRequiredService<MainViewModel>().Items.Count(i => i.Tag as string == HostChecks.Id) == 1;
}
