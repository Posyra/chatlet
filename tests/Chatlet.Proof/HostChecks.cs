using System.Text.Json.Nodes;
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
        await File.WriteAllTextAsync(file, """{"Version":"1.0.0","BubbleWidth":20,"BubbleHeight":580,"Future":true}""");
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
        using (var flow = new RoutingChecks()) await flow.RunAsync(host, output, check);
        await host.DrainUIAsync();
        var disabled = await host.ModManager.SetEnabledAsync(Id, false);
        check(disabled.Status == ModOperationStatus.Applied && !host.ModManager.IsRestartRequired, $"deactivate without restart ({disabled.Status})");
        check(!HubChecks.Registered(host), "deactivation removes the sidebar route");
        var chat = host.Services.GetRequiredService<ChatWindow>();
        check(chat.IsVisible && chat.Opacity == 1 && RoutingChecks.Entry(chat) is null, "disabling with the bubble open restores full chat and removes its title action");
        foreach (var diagnostic in disabled.Diagnostics) Console.WriteLine(diagnostic);
        var loaded = JsonNode.Parse(await File.ReadAllTextAsync(file))!;
        check(loaded["BubbleWidth"]?.GetValue<int>() == 320 && loaded["BubbleHeight"]?.GetValue<int>() == 580 &&
              loaded["Future"]?.GetValue<bool>() == true && loaded["HasTitleButton"]?.GetValue<bool>() == true,
              "settings persist normalized defaults and retain future fields");
        var restart = await host.ModManager.SetEnabledAsync(Id, true);
        check(restart.Status == ModOperationStatus.Applied && host.Mods.IsAvailable(Id), "re-enable after cleanup");
        var remove = await host.ModManager.UninstallAsync(Id);
        check(remove.Status == ModOperationStatus.Applied && !host.ModManager.IsRestartRequired && !host.Mods.IsAvailable(Id), "uninstall releases registrations");
    }

    private static void CheckSettings(IModTestContext host, Action<bool, string> check)
    {
        var view = host.Services.GetRequiredService<IModSettingsRegistry>().CreateView(Id) as SettingsItemsControl;
        var groups = view?.ItemsSource?.OfType<SettingsGroupItem>().ToArray() ?? [];
        var items = groups.SelectMany(g => g.Children ?? []).ToArray();
        check(groups.Length == 7 && items.Length >= 55, $"native settings expose {items.Length} options in {groups.Length} groups");
        check(items.All(item => item.HeaderKey is DynamicLocaleKey { Key: string key } &&
            LocaleManager.TryGetString(key, LocaleName.En, out var en) && !string.IsNullOrWhiteSpace(en) &&
            LocaleManager.TryGetString(key, LocaleName.ZhHans, out var zh) && !string.IsNullOrWhiteSpace(zh)), "every setting has English and Chinese copy");
    }
}
