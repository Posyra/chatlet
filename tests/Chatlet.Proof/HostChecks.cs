using System.Text.Json.Nodes;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Everywhere.Configuration;
using Everywhere.I18N;
using Everywhere.Modding;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Posyra.Chatlet.Proof;

internal static class HostChecks
{
    public const string Id = PackageChecks.ModId;

    public static async Task RunAsync(IModTestContext host, string zip, string output, Action<bool, string> check)
    {
        var file = Path.Combine(host.GetModDataDirectory(Id), "settings.json");
        await File.WriteAllTextAsync(file, """{"Version":"1.0.0","Palette":2,"BubbleWidth":20,"BubbleHeight":580,"Future":true}""");
        var imported = await host.ModManager.ImportZipAsync(zip);
        check(host.Mods.IsAvailable(Id), $"isolated import and enable ({imported.Status})");
        if (!host.Mods.IsAvailable(Id))
        {
            foreach (var diagnostic in imported.Diagnostics) Console.WriteLine(diagnostic);
            return;
        }
        check(HubChecks.Registered(host), "the installed package owns one sidebar route");
        CheckSettings(host, check);
        await ShowcaseChecks.RunAsync(host, output, check);
        var lifetime = await ExerciseAsync(host, output, check);
        // Leave the input callback's stack and flush its queued layout and render work.
        // The live, focused floating window remains open for the entire disable call.
        await Tools.Pump(host, 4);
        if (Environment.GetEnvironmentVariable("CHATLET_TEST_UI_GRAPH") == "active") await ReportAsync();
        var disabled = await Tools.WithRendering(host.ModManager.SetEnabledAsync(Id, false));
        check(disabled.Status == ModOperationStatus.Applied && !host.ModManager.IsRestartRequired, $"deactivate without restart ({disabled.Status})");
        if (disabled.Status != ModOperationStatus.Applied)
        {
            Console.WriteLine($"Retained after disable: shell={lifetime.Shell.IsAlive}, editor={lifetime.Editor.IsAlive}, entry={lifetime.Entry.IsAlive}");
            await Tools.Pump(host, 60);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Console.WriteLine($"Retained one second later: shell={lifetime.Shell.IsAlive}, editor={lifetime.Editor.IsAlive}, entry={lifetime.Entry.IsAlive}");
        }
        if (disabled.Status != ModOperationStatus.Applied && Environment.GetEnvironmentVariable("CHATLET_TEST_UI_GRAPH") == "failure")
            await ReportAsync();
        check(lifetime.Scroller.Parent is null && lifetime.Scroller.GetVisualParent() is null && lifetime.Scroller.Content is null &&
            !lifetime.Shell.IsAlive && !lifetime.Editor.IsAlive, "a framework-retained ScrollViewer cannot keep the transcript, editor or window alive");
        GC.KeepAlive(lifetime.Scroller);
        check(!HubChecks.Registered(host), "deactivation removes the sidebar route");
        var chat = host.Services.GetRequiredService<ChatWindow>();
        check(chat.IsVisible && chat.Opacity == 1 && RoutingChecks.Entry(chat) is null, "disabling with the bubble open restores full chat and removes its title action");
        foreach (var diagnostic in disabled.Diagnostics) Console.WriteLine(diagnostic);
        var loaded = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        check(loaded["ClientPaletteRevision"]?.GetValue<int>() == 1 && loaded["Palette"]?.GetValue<int>() == (int)Posyra.Chatlet.Services.PaletteChoice.Iris,
            "an explicit non-default accent survives upgrade");
        check(loaded["BubbleWidth"]?.GetValue<int>() == 320 && loaded["BubbleHeight"]?.GetValue<int>() == 580 &&
              loaded["Future"]?.GetValue<bool>() == true && loaded["HasTitleButton"]?.GetValue<bool>() == true,
              "settings persist normalized defaults and retain future fields");
        var restart = await host.ModManager.SetEnabledAsync(Id, true);
        check(restart.Status == ModOperationStatus.Applied && host.Mods.IsAvailable(Id), "re-enable after cleanup");
        var header = await SidebarHeaderChecks.OpenAsync(host, check);
        var remove = await host.ModManager.UninstallAsync(Id);
        header.Dispose();
        check(remove.Status == ModOperationStatus.Applied && !host.ModManager.IsRestartRequired && !host.Mods.IsAvailable(Id), "uninstall releases registrations");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<(WeakReference Shell, WeakReference Editor, WeakReference Entry, ScrollViewer Scroller)> ExerciseAsync(
        IModTestContext host, string output, Action<bool,string> check)
    {
        using var flow = new RoutingChecks();
        await flow.RunAsync(host, output, check);
        return (new(flow.Bubble), new(Tools.Find<ChatTextEditor>(flow.Bubble!, "Editor")),
            new(RoutingChecks.Entry(host.Services.GetRequiredService<ChatWindow>())), Tools.Find<ScrollViewer>(flow.Bubble!, "Feed")!);
    }

    private static async Task ReportAsync()
    {
        var start = new System.Diagnostics.ProcessStartInfo("python3") { UseShellExecute = false };
        start.ArgumentList.Add("tests/retention/report.py");
        using var report = System.Diagnostics.Process.Start(start);
        if (report is not null) await report.WaitForExitAsync();
    }

    private static void CheckSettings(IModTestContext host, Action<bool, string> check)
    {
        var view = host.Services.GetRequiredService<IModSettingsRegistry>().CreateView(Id) as SettingsItemsControl;
        var groups = view?.ItemsSource?.OfType<SettingsGroupItem>().ToArray() ?? [];
        var items = groups.SelectMany(g => g.Children ?? []).ToArray();
        check(groups.Length == 7 && items.Length == 85, $"native settings expose {items.Length} options in {groups.Length} groups");
        check(items.All(item => item.HeaderKey is DynamicLocaleKey { Key: string key } &&
            LocaleManager.TryGetString(key, LocaleName.En, out var en) && !string.IsNullOrWhiteSpace(en) &&
            LocaleManager.TryGetString(key, LocaleName.ZhHans, out var zh) && !string.IsNullOrWhiteSpace(zh)), "every setting has English and Chinese copy");
    }
}
