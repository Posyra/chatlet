using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Everywhere.I18N;
using Everywhere.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Use the same live API instance as the three packages, never a second copy loaded by the test runner.</summary>
internal static class ProjectionChecks
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static async Task ProjectAsync(IModTestContext host, ChatWindow chat, Window bubble, Action<bool, string> check)
    {
        var api = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.IsCollectible && a.GetName().Name == "Everywhere.Mods.Api");
        Type Contract(string name) => api.GetType("Everywhere.Mods.Api." + name, throwOnError: true)!;
        var chatApi = Contract("EverywhereApi").GetProperty("Chat")!.GetValue(null);
        var registry = Contract("IChatApi").GetProperty("UI")!.GetValue(chatApi);
        var count = 0;
        var command = new RelayCommand(() => count++);
        var actionType = Contract("ChatActionContribution");
        IDisposable Install(string slot, string id)
        {
            var action = Activator.CreateInstance(actionType)!;
            actionType.GetProperty("Id")!.SetValue(action, "fixture." + id);
            actionType.GetProperty("TitleKey")!.SetValue(action, new DirectLocaleKey("Fixture"));
            actionType.GetProperty("Command")!.SetValue(action, command);
            return (IDisposable)Contract("IChatUIRegistry").GetMethod("Contribute")!.Invoke(registry, [slot, action, null])!;
        }
        Button[] Projected(Control target) => target.GetVisualDescendants().OfType<Button>().Where(b => b.Command == command).ToArray();
        var text = chat.ViewModel.ChatInputAreaText;
        var editor = Find<ChatTextEditor>(bubble, "Editor");
        using (Install("composer.above", "notice"))
        using (Install("composer.leading", "first"))
        using (Install("composer.trailing", "last"))
        {
            await Pump(host, 18);
            var targets = Projected(bubble);
            var originals = Projected(chat);
            check(targets.Length == 3 && originals.Length == 3 && !targets.Intersect(originals).Any() &&
                targets.All(b => b.IsEffectivelyVisible) && ReferenceEquals(editor, Find<ChatTextEditor>(bubble, "Editor")),
                $"live contributions get independent controls on all three composer zones ({targets.Length} bubble, {originals.Length} host)");
            Click(bubble, targets.Last());
            await Pump(host);
            check(count == 1 && chat.ViewModel.ChatInputAreaText == text && !chat.IsVisible,
                $"projecting a command preserves the draft and invokes only the chosen action ({count} calls)");
            using (Install("composer.leading", "later"))
            {
                await Pump(host, 8);
                var leading = Find<Panel>(bubble, "ComposerLeading")!;
                var trailing = Find<Panel>(bubble, "ComposerTrailing")!;
                var tools = Projected(bubble);
                check(tools.Length == 4 && Projected(leading).Length == 2 && Projected(trailing).Length == 1 &&
                    tools.Skip(1).Take(2).SequenceEqual(Projected(leading)) && tools.Last() == Projected(trailing).Single(),
                    "updating one tool group preserves the leading and trailing order of live projections");
            }
            var notices = new List<IDisposable>();
            try
            {
                for (var i = 0; i < 5; i++) notices.Add(Install("composer.above", "extra" + i));
                await Pump(host, 18);
                var above = Find<Panel>(bubble, "ComposerAbove")!;
                var view = above.FindAncestorOfType<ScrollViewer>()!;
                view.ScrollToEnd();
                await Pump(host, 6);
                var y = editor?.TranslatePoint(default, bubble)?.Y;
                check(view.Bounds.Height is > 0 and <= 82 && view.Offset.Y > 0 && y >= 0 && y + editor!.Bounds.Height <= bubble.ClientSize.Height &&
                    editor.Text == text, "several projected notices scroll in a bounded area without pushing the editor out of the bubble");
            }
            finally { foreach (var notice in notices) notice.Dispose(); }
        }
        await Pump(host, 15);
        check(Projected(bubble).Length == 0 && Projected(chat).Length == 0 &&
            Find<ChatTextEditor>(bubble, "Editor") == editor && editor?.Text == text,
            "removing live contributions retires both sets of views without replacing the editor");
    }

    public static async Task StartersAsync(IModTestContext host, ChatWindow chat, Window bubble, string output, Action<bool, string> check)
    {
        var initial = chat.FindControl<Control>("ChatEmptyStateView");
        if (initial is null)
        {
            check(!chat.GetVisualDescendants().OfType<Button>().Any(b => b.Name is "ContextInsightStart" or "FrameletStartCapture"),
                "older hosts keep their own blank-chat layout without duplicate starter buttons");
            return;
        }
        var fresh = chat.ViewModel.ChatContextManager.CreateChat(true);
        await Pump(host, 32);
        Button? Starter(Window owner, string name) => owner.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.Name == name);
        var capture = Starter(chat, "FrameletStartCapture");
        var history = Starter(chat, "FrameletStartHistory");
        var budget = Starter(chat, "ContextInsightStart");
        check(capture is { IsEffectivelyVisible: true } && history is { IsEffectivelyVisible: true } &&
            budget is { IsEffectivelyVisible: true }, "both companions share the real starter footer below native strategies");
        budget?.BringIntoView();
        await Pump(host, 24);
        Save((Control)chat.Content!, output, "linked-starters");
        var view = (SettingsItemsControl)host.Services.GetRequiredService<IModSettingsRegistry>().CreateView(HostChecks.Id)!;
        var options = view.ItemsSource!.OfType<SettingsGroupItem>().SelectMany(g => g.Children ?? []).ToArray();
        async Task Toggle(string key, bool enabled)
        {
            options.Single(i => i.HeaderKey is DynamicLocaleKey { Key: string label } && label == "Chatlet_" + key)
                .SetCurrentValue(SettingsItem.ValueProperty, enabled);
            await Pump(host, 20);
        }
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        await Toggle("IsAutoHeight", false);
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 28);
        var projected = Starter(bubble, "FrameletStartCapture");
        check(projected is { IsEffectivelyVisible: true } && !ReferenceEquals(projected, capture) &&
            Starter(bubble, "FrameletStartHistory") is { IsEffectivelyVisible: true } && Starter(bubble, "ContextInsightStart") is null,
            "a blank fixed-size bubble projects capsule-ready controls and excludes primary-only views");
        Save((Control)bubble.Content!, output, "bubble-starters");
        await Toggle("HasFrameletTools", false);
        check(Starter(bubble, "FrameletStartCapture") is not { IsEffectivelyVisible: true }, "the Framelet preference also suppresses its starter actions");
        await Toggle("HasFrameletTools", true);
        var editor = Find<ChatTextEditor>(bubble, "Editor")!;
        editor.Text = "Keep this new draft";
        await Pump(host, 14);
        check(Starter(bubble, "FrameletStartCapture") is null && fresh.Input.Draft.Text == editor.Text,
            "typing retires the starter projection without touching the draft");
        editor.Text = string.Empty;
        await Pump(host, 14);
        check(Starter(bubble, "FrameletStartCapture") is { IsEffectivelyVisible: true }, "clearing the draft restores a single starter row");
        await Toggle("IsAutoHeight", true);
        check(Starter(bubble, "FrameletStartCapture") is null && !fresh.Data.HasHistory,
            "automatic height keeps the one-line launcher free of starter actions");
        KeyPress(bubble, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 22);
    }

    public static async Task SidebarsAsync(IModTestContext host, ChatWindow chat, Window bubble, Action<bool, string> check)
    {
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var content = chat.FindControl<Border>("RightSidebarContentHost")!;
        var tabs = chat.FindControl<StackPanel>("RightSidebarTabsPanel")!;
        var original = chat.ViewModel.ChatContextManager.Current;
        var text = original.Input.Draft.Text;
        var tab = tabs.Children.OfType<Button>().Single(b => b.Name == "PART_RightTab_posyra.context-insight.tab.inspector");
        var close = tab.GetVisualDescendants().OfType<Button>().Single();
        Click(chat, close);
        await Pump(host, 16);
        check(content.Child is null, "closing the inspector leaves its template available to companions");
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 26);
        KeyPress(bubble, Key.H, primary);
        await Pump(host, 28);
        check(chat.IsVisible && !bubble.IsVisible && chat.FindControl<ShadUI.Drawer>("LeftSidebarDrawer")!.IsOpened &&
            chat.ViewModel.PersistentState.IsChatWindowHistoryOpened && content.Child is null,
            "the bubble history shortcut opens the native left sidebar without inventing a right tab");
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 27);
        KeyPress(bubble, Key.I, primary | KeyModifiers.Shift);
        await Pump(host, 24);
        Click(bubble, Find<Button>(bubble, "Insights.Full")!);
        await Pump(host, 28);
        check(chat.IsVisible && !bubble.IsVisible && content.Child is Border { Name: "ContextInsightDrawer" } &&
            chat.FindControl<ShadUI.Drawer>("LeftSidebarDrawer")!.IsOpened && chat.ViewModel.ChatContextManager.Current == original &&
            original.Input.Draft.Text == text, "returning from the bubble recreates a closed inspector without disturbing history or input");
        KeyPress(chat, Key.H, primary);
        await Pump(host, 20);
        var originalSize = chat.ClientSize;
        var overlay = chat.FindControl<ShadUI.Drawer>("RightSidebarDrawer")!;
        chat.PlatformImpl!.Resize(new Size(468, originalSize.Height), WindowResizeReason.User);
        await Pump(host, 25);
        check(chat.Morphology == ChatWindowMorphology.Compact && overlay.IsOpened &&
            overlay.DisplayMode == ShadUI.DrawerDisplayMode.Overlay && content.Child is Border { Name: "ContextInsightDrawer" },
            "the same inspector becomes an overlay in a narrow full chat");
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 28);
        check(bubble.IsVisible && !chat.IsVisible && Find<ChatTextEditor>(bubble, "Editor")?.Text == text &&
            chat.ViewModel.ChatContextManager.Current == original, "the bubble shortcut works even while the native overlay covers title actions");
        KeyPress(bubble, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 28);
        if (overlay.IsOpened) Click(chat, chat.FindControl<ToggleButton>("RightSidebarToggleButton")!);
        await Pump(host, 22);
        Click(chat, Entry(chat)!);
        await Pump(host, 28);
        check(bubble.IsVisible && !chat.IsVisible && original.Input.Draft.Text == text,
            "dismissing the narrow overlay exposes a working pinned action for returning to the same bubble");
        KeyPress(bubble, Key.B, primary | KeyModifiers.Shift);
        await Pump(host, 27);
        chat.PlatformImpl!.Resize(originalSize, WindowResizeReason.User);
        await Pump(host, 22);
    }
}
