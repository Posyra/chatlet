using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Services;
using ShadUI;
using static Posyra.Chatlet.Proof.Tools;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Proof;

internal static class ThemeChecks
{
    public static async Task RunAsync(IModTestContext host, Action<bool, string> check)
    {
        await MotionAsync(host, check);
        var app = Application.Current!;
        var requested = app.RequestedThemeVariant;
        var appearance = AppearanceManager.Shared;
        var originalAccent = appearance.EffectiveAccentColor;
        var temporary = new ResourceDictionary();
        var settings = new ChatletSettings { Motion = MotionChoice.Off };
        using var monitor = new ClientTheme();
        var kit = Kit.For(settings);
        var custom = Kit.For(new ChatletSettings { Theme = ThemeChoice.Light, Palette = PaletteChoice.Iris });
        var fixedPaper = custom.Paper.Color;
        var fixedFill = custom.Main.Solid.Color;
        var active = kit.Button(null, "Example", "Example", () => { }, Tone.Solid);
        var gradient = Kit.Wash(kit.Paper, kit.Tint);
        var border = new Border { Background = gradient, Child = active };
        var win = new Window { Content = border, Width = 300, Height = 120, RequestedThemeVariant = kit.Theme };
        var fill = active.Background;
        async Task Settle()
        {
            for (var n = 0; n < 4; n++) { await host.DrainUIAsync(); await Task.Delay(8); }
        }
        try
        {
            win.Show();
            check(settings.Palette == PaletteChoice.Everywhere && settings.Theme == ThemeChoice.System, "client theme and accent are both defaults");
            foreach (var variant in new[] { ThemeVariant.Dark, ThemeVariant.Light })
            {
                app.RequestedThemeVariant = variant;
                await Settle();
                Color Value(string key) => app.TryGetResource(key, variant, out var raw) && raw is Color color ? color : throw new InvalidOperationException(key);
                check(win.ActualThemeVariant == variant && kit.IsDark == (variant == ThemeVariant.Dark) &&
                    kit.Paper.Color == Value("PopupBackgroundColor") && kit.Ink.Color == Value("ForegroundColor") &&
                    kit.Line.Color == Value("BorderColor") && gradient.GradientStops[0].Color == kit.Paper.Color,
                    $"{variant} resolves real client text, border, popups and gradients on the same window ({win.ActualThemeVariant}, {kit.Paper.Color})");
                foreach (var accent in new[] { Color.Parse("#FCF25D"), Color.Parse("#FA58A9"), Color.Parse("#080510"), originalAccent })
                {
                    appearance.UpdateAccentColor(accent);
                    await Settle();
                    check(fill == active.Background && kit.Main.Solid.Color == accent && ((ISolidColorBrush)fill!).Color == accent &&
                        gradient.GradientStops[1].Color == kit.Main.Tint.Color && Ratio(kit.Main.Ink.Color, kit.Main.Tint.Color) >= 4.5 &&
                        Ratio(kit.OnSolid.Color, accent) >= 4.5 && Ratio(kit.OnSolid.Color, kit.Main.Active.Color) >= 4.5,
                        $"{variant} accent {accent} updates existing controls and keeps readable text and pressed state");
                }
            }
            check(custom.Paper.Color == fixedPaper && custom.Main.Solid.Color == fixedFill && !custom.IsDark,
                "explicit light and custom accent choices survive client appearance edits");
            var borderColor = Color.FromRgb(23, 94, 108);
            temporary["BorderColor"] = borderColor;
            app.Resources.MergedDictionaries.Add(temporary);
            await Settle();
            check(kit.Line.Color == borderColor, "a live client resource dictionary edit reaches existing controls");
            app.Resources.MergedDictionaries.Remove(temporary);
            await Settle();
            monitor.Dispose();
            var previous = kit.Main.Solid.Color;
            appearance.UpdateAccentColor(Colors.Orange);
            await Settle();
            check(kit.Main.Solid.Color == previous, "disposal stops theme updates without rewriting any client setting");
        }
        finally
        {
            win.Close();
            app.Resources.MergedDictionaries.Remove(temporary);
            appearance.UpdateAccentColor(originalAccent);
            app.RequestedThemeVariant = requested;
            await Settle();
        }
    }

    private static async Task MotionAsync(IModTestContext host, Action<bool, string> check)
    {
        var saved = MotionAssist.IsReducedMotion;
        var settings = new ChatletSettings { Motion = MotionChoice.System };
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Motion");
        try
        {
            MotionAssist.IsReducedMotion = false;
            using var windows = new RoutingChecks();
            using var session = new ChatSession(host.Services, settings, _ => false, logger);
            session.Start();
            var root = session.Bridge.Manager.CreateChat(true);
            root.Input.Draft.Text = "Draft across motion changes";
            session.Bridge.Run(Intent.Expand);
            await Pump(host, 22);
            var shell = windows.Bubble!;
            var before = Find<ChatTextEditor>(shell, "Editor")!;
            check(MotionPreference.Resolve(MotionChoice.System) == MotionChoice.Full && !MotionAssist.GetIsReducedMotion(before),
                "an explicit host motion override takes precedence over a second OS lookup");
            MotionAssist.IsReducedMotion = true;
            await Pump(host, 12);
            var after = Find<ChatTextEditor>(shell, "Editor")!;
            check(MotionPreference.Resolve(MotionChoice.System) == MotionChoice.Reduced && MotionAssist.GetIsReducedMotion(after) &&
                after.Text == root.Input.Draft.Text && !ReferenceEquals(before, after),
                "a live host preference reaches an open bubble and native editor without losing its draft");
            settings.Motion = MotionChoice.Off;
            await Pump(host, 12);
            var still = Find<ChatTextEditor>(shell, "Editor")!;
            MotionAssist.IsReducedMotion = false;
            await Pump(host, 8);
            check(MotionPreference.Resolve(settings.Motion) == MotionChoice.Off && MotionAssist.GetIsReducedMotion(still) &&
                Find<ChatTextEditor>(shell, "Editor") == still && !MotionAssist.IsReducedMotion,
                "the local Off preference stays scoped to Chatlet when the host resumes animations");
            session.Bridge.Run(Intent.Hide);
        }
        finally { MotionAssist.IsReducedMotion = saved; }
    }

    private static double Ratio(Color a, Color b)
    {
        static double Linear(double v) => v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        static double L(Color c) => .2126 * Linear(c.R / 255d) + .7152 * Linear(c.G / 255d) + .0722 * Linear(c.B / 255d);
        var l = L(a);
        var r = L(b);
        return (Math.Max(l, r) + .05) / (Math.Min(l, r) + .05);
    }
}
