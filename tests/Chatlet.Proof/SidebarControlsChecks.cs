using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Everywhere.Harness;
using Everywhere.Modding;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class SidebarControlsChecks
{
    public static async Task PackageAsync(IModTestContext host, string zip, string output, Action<bool, string> check)
    {
        var import = await host.ModManager.ImportZipAsync(zip);
        check(import.Status == ModOperationStatus.Applied, "the isolated package is available for native sidebar verification");
        var chat = host.Services.GetRequiredService<ChatWindow>();
        var draft = chat.ViewModel.ChatContextManager.CreateChat(true).Input.Draft;
        draft.Text = Of("保留这条草稿，等会儿继续。", "Keep this draft for later.");
        chat.IsWindowPinned = true;
        chat.Show();
        chat.SizeToContent = SizeToContent.Manual;
        chat.PlatformImpl!.Resize(new Size(865, 744), WindowResizeReason.User);
        await Pump(host, 16);
        using var windows = new RoutingChecks();
        await RunAsync(host, chat, windows, output, check, keepOpen: true);
        await Pump(host, 6);
        var result = await WithRendering(host.ModManager.SetEnabledAsync(HostChecks.Id, false));
        check(result.Status == ModOperationStatus.Applied && !host.ModManager.IsRestartRequired &&
            !chat.RightSidebar.Tabs.Any(t => t.Id == ChatExtensions.SidebarId) && Find<Control>(chat, "Sidebar") is null,
            $"disabling the mod retires its open controls tab and lease without restart ({result.Status})");
        chat.Hide();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static async Task RunAsync(IModTestContext host, ChatWindow chat, RoutingChecks windows, string output,
        Action<bool, string> check, bool keepOpen = false)
    {
        var content = chat.FindControl<Border>("RightSidebarContentHost")!;
        var sidebar = chat.RightSidebar;
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = transport.Requests;
        var current = chat.ViewModel.ChatContextManager.Current;
        var draft = current.Input.Draft.Text;
        var persistent = chat.ViewModel.PersistentState;
        var oldWidth = persistent.ChatWindowRightSidebarDrawerWidth;
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        const string tab = ChatExtensions.SidebarId;
        async Task<Border> Open()
        {
            if (!sidebar.IsOpened) sidebar.IsOpened = true;
            await Pump(host, 24);
            if (sidebar.ActiveTabId != "everywhere.tab.new") Click(chat, chat.FindControl<Button>("RightSidebarNewTabButton")!);
            await Pump(host, 12);
            var tile = content.GetVisualDescendants().OfType<Button>().Single(b => b.DataContext is ChatRightSidebarTemplate { Id: tab });
            check(tile.Focusable && AutomationProperties.GetName(tile) == Title && tile.Bounds.Height > 40,
                "the native start page contains one labeled, focusable Chatlet launcher");
            Click(chat, tile);
            await Wait(host, () => sidebar.ActiveTabId == tab, "the native controls tab");
            await Pump(host, 15);
            return Find<Border>(content, "Sidebar")!;
        }

        check(!sidebar.Tabs.Any(t => t.Id == tab) && Find<Control>(chat, "Sidebar") is null,
            "registering the launcher does not pre-open the tab or instantiate a second workbench");
        try
        {
            persistent.ChatWindowRightSidebarDrawerWidth = 260;
            var view = await Open();
            var viewport = (ScrollViewer)view.Child!;
            var automatic = Find<Button>(view, "Automatic")!;
            var before = automatic.Tag;
            check(view.Bounds.Width > 0 && view.Bounds.Width <= 265 && viewport.Extent.Width <= view.Bounds.Width + 1 &&
                new[] { "Launch.Expand", "Launch.Fold", "Automatic", "Scene.Selection.Remember" }.All(key =>
                    Find<Button>(view, key) is { IsEffectivelyVisible: true, Bounds.Width: > 20 } item &&
                    item.TranslatePoint(new Point(item.Bounds.Width, 0), view) is { X: > 0 } point && point.X <= view.Bounds.Width + 1),
                $"controls fit the narrowest native sidebar ({view.Bounds.Width:0} DIP)");
            var labels = view.GetVisualDescendants().OfType<TextBlock>().ToArray();
            check(Enum.GetValues<Scene>().All(scene => labels.Any(label => label.Text == Scenes.Label(scene) &&
                label.Bounds.Width > 0 && label.TextLayout.TextLines.All(line => !line.HasCollapsed))),
                "every scene name is readable at minimum width, including both Framelet actions");
            Save(view, output, "controls-narrow", 1.5);
            Click(chat, automatic);
            await Pump(host, 6);
            check(!Equals(before, automatic.Tag) && chat.IsVisible && windows.Bubble?.IsVisible != true,
                "the automatic switch edits the same settings without leaving full chat");
            Click(chat, automatic);
            await Pump(host, 6);
            check(Equals(before, automatic.Tag), "the automatic switch restores the original preference");
            persistent.ChatWindowRightSidebarDrawerWidth = 358;
            var again = await Open();
            check(!ReferenceEquals(again, view) && view.Child is null && sidebar.Tabs.Count(t => t.Id == tab) == 1,
                "selecting the launcher again reuses the tab and releases the previous controls");
            Save(again, output, "controls-sidebar", 1.5);
            var launch = Find<Button>(again, "Launch.Expand")!;
            Click(chat, launch);
            await Wait(host, () => windows.Bubble?.IsVisible == true && !chat.IsVisible, "controls → bubble");
            await Pump(host, 20);
            check(Find<ChatTextEditor>(windows.Bubble!, "Editor")?.Text == draft &&
                chat.ViewModel.ChatContextManager.Current == current && transport.Requests == requests,
                "the sidebar opens the existing draft, without creating a conversation or a request");
            KeyPress(windows.Bubble!, Key.B, primary | KeyModifiers.Shift);
            await Wait(host, () => chat.IsVisible && windows.Bubble?.IsVisible == false && chat.Opacity == 1, "return from controls");
            await Pump(host, 18);
            check(sidebar.ActiveTabId == tab && sidebar.IsOpened && current.Input.Draft.Text == draft,
                "returning to the native chat preserves its selected tab and draft");
            sidebar.CloseTab(tab);
            await Pump(host, 16);
            launch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(again.Child is null && !sidebar.Tabs.Any(t => t.Id == tab) && chat.IsVisible && windows.Bubble?.IsVisible != true,
                "closing the native tab detaches its controls and ignores stale launch clicks");
            if (keepOpen) await Open();
        }
        finally
        {
            if (!keepOpen) sidebar.CloseTab(tab);
            persistent.ChatWindowRightSidebarDrawerWidth = oldWidth;
            await Pump(host, 16);
        }
    }
}
