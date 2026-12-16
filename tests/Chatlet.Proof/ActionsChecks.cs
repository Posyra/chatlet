using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DynamicData;
using Everywhere.AI;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;

namespace Posyra.Chatlet.Proof;

internal static class ActionsChecks
{
    public static async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var model = native.ViewModel;
        var offline = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var count = offline.Requests;
        var first = BubbleChecks.AddAssistant(model.Settings, "Harbor");
        var selected = BubbleChecks.AddAssistant(model.Settings, "海岸向导");
        selected.Configuration.Schema = ModelProviderSchema.OpenAIResponses;
        selected.OpenAIResponsesOptions.ReasoningEffort = "minimal|low|medium|high";
        var root = model.ChatContextManager.CreateChat(false);
        var attachment = new TextSelectionAttachment("The tide turned at the old pier.");
        root.Input.Draft.AttachmentsSource.Add(attachment);
        root.Input.Draft.Text = "保留草稿";
        var popups = new Dictionary<string, Button>();
        using var loaded = Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
        {
            if (AutomationProperties.GetAutomationId(button) is { } id && id.StartsWith("Chatlet.Menu.", StringComparison.Ordinal))
                popups[id[13..]] = button;
        }, RoutingStrategies.Direct, true);
        var s = new ChatletSettings { Motion = MotionChoice.Off, Theme = ThemeChoice.Dark };
        var actions = new List<Intent>();
        var bridge = new ChatBridge(native, s, id => false, actions.Add);
        using var shell = new FloatingChat(bridge);
        shell.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 22);
        shell.Refresh();
        await Pump(host, 6);
        async Task Show(string id, string expected, string name)
        {
            popups.Clear();
            Click(shell, Find<Button>(shell,id)!);
            await Pump(host, 10);
            var open = popups[expected].GetVisualAncestors().OfType<Border>().First(b => AutomationProperties.GetAutomationId(b) == "Chatlet.Menu.Frame");
            check(open.Bounds is { Width: <= 320, Height: <= 516 } && popups.Values.All(b => b.Bounds is { Width: > 0, Height: >= 30 }), name + " has one bounded panel and complete action hit targets");
            var scroll = popups[expected].FindAncestorOfType<ScrollViewer>()!;
            check(scroll.Extent.Height <= scroll.Viewport.Height + 1 && popups.Values.All(b =>
                b.TranslatePoint(default, open) is { } p && p.Y >= 0 && p.Y + b.Bounds.Height <= open.Bounds.Height),
                $"{name} fits from first to last action, even over a one-line bubble ({scroll.Extent.Height} in {scroll.Viewport.Height})");
            Save(open, output, name, 1.5);
        }
        await Show("More", "Settings", "menu-more");
        check(!popups.ContainsKey("Temporary") && !popups.ContainsKey("Hide") &&
            Find<Button>(shell, "Session")?.IsEffectivelyVisible == true && Find<Button>(shell, "Hide")?.IsEffectivelyVisible == true,
            "session and hide live in the title bar, never the More menu");
        var firstAction = popups["New"];
        check(!popups.Values.Any(button => button.IsKeyboardFocusWithin) && popups.Values.All(button =>
            button.FocusAdorner?.Build() is Border { CornerRadius.TopLeft: > 0, IsHitTestVisible: false, BorderThickness.Top: > 0 }),
            "a pointer-opened menu has no preselected row and only uses solid rounded keyboard focus");
        firstAction.Focus();
        KeyPress(firstAction, Key.Down);
        await Pump(host, 3);
        check(popups["History"].IsKeyboardFocusWithin, "Down advances keyboard focus through the actual menu");
        KeyPress(popups["History"], Key.Escape);
        await Pump(host, 5);
        check(shell.IsOpen && actions.Count == 0 && !firstAction.IsAttachedToVisualTree(), "Escape detaches a menu and retains the conversation");
        await Show("Prompts", "Prompt1", "menu-strategies");
        check(model.StrategiesSnapshot is { Count: >= 3 } && popups.ContainsKey("Strategy3"),
            "the lightning menu includes the host's selection-aware actions alongside custom draft prompts");
        popups["Strategy1"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 8);
        check(model.SelectedStrategy is { } picked && model.StrategiesSnapshot!.Contains(picked) && picked.Id.EndsWith(".help", StringComparison.Ordinal) && root.Input.Draft.Text == "保留草稿" &&
            root.Input.Draft.Attachments.Single() == attachment && offline.Requests == count, "selecting an action uses the host draft strategy and keeps attachments without sending");
        model.SelectedStrategy = null;
        shell.Refresh();
        await Show("Add", "File", "menu-files");
        popups["Image"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(actions.Last() == Intent.Image, "a dedicated image picker sits beside documents and the clipboard");
        await root.DispatchAsync(() =>
        {
            root.Data.StartTurn(new UserChatMessage("Which path?", []));
            var answer = new AssistantChatMessage();
            answer.AddSpan(new AssistantChatMessageTextSpan("Along the sea wall."));
            root.Data.Append(answer);
        });
        shell.Refresh();
        await Pump(host, 18);
        await Show("Effort", "Effort.4", "menu-effort");
        popups["Effort.4"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host);
        check(selected.OpenAIResponsesOptions.SelectedReasoningEffort == "high" && offline.Requests == count,
            "the bubble applies only a reasoning value advertised by the active host model");
        check(!EffortChoices.TryApply(selected.OpenAIResponsesOptions, selected.Configuration, "unsupported", EffortToggle.On) &&
            !EffortChoices.TryApply(selected.OpenAIResponsesOptions, selected.Configuration, null, EffortToggle.Off) &&
            selected.OpenAIResponsesOptions.SelectedReasoningEffort == "high", "out-of-range and unsupported toggle changes are rejected");
        await Show("Effort", "Effort.1", "menu-effort-current");
        var staleOption = popups["Effort.1"];
        model.Settings.Model.SelectedCustomAssistant = first;
        staleOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 5);
        check(selected.OpenAIResponsesOptions.SelectedReasoningEffort == "high" && model.Settings.Model.SelectedCustomAssistant == first,
            "switching models invalidates an open reasoning picker");
        model.Settings.Model.SelectedCustomAssistant = selected;
        if (selected.Configuration.GetType().GetProperty("DefaultReasoningCapabilities") is { CanWrite: true } capabilities)
        {
            selected.Configuration.Schema = ModelProviderSchema.OpenAI;
            selected.OpenAIOptions.ReasoningEffort = null;
            var values = capabilities.PropertyType.GetProperty("EffortValues")!.PropertyType;
            capabilities.SetValue(selected.Configuration, Activator.CreateInstance(capabilities.PropertyType, true, Activator.CreateInstance(values)));
            shell.Refresh();
            await Pump(host, 8);
            await Show("Effort", "Effort.Off", "menu-toggle");
            popups["Effort.Off"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Pump(host, 4);
            check(EffortChoices.Read(selected.OpenAIOptions, selected.Configuration) is { Mode: EffortMode.Disabled, CanToggle: true, EffortValues.Count: 0 },
                "a toggle-only assistant honors Off without synthetic effort levels");
            await Show("Effort", "Effort.On", "menu-toggle-on");
            popups["Effort.On"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Pump(host, 3);
            check(EffortChoices.Read(selected.OpenAIOptions, selected.Configuration).Mode == EffortMode.Enabled,
                "the native reasoning switch can be enabled again from the bubble");
        }
        else
        {
            selected.OpenAIResponsesOptions.ReasoningEffort = "  low ｜ high ";
            check(EffortChoices.Read(selected.OpenAIResponsesOptions, selected.Configuration) is { CanToggle: false, EffectiveEffort: "high", EffortValues.Count: 2 },
                "older effort-only hosts resolve full-width separators without showing a fictitious switch");
        }
        shell.Refresh();
        await Pump(host, 6);
        await Show("More", "Models", "menu-expanded");
        popups["Models"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 8);
        var target = model.Settings.Model.CustomAssistants.IndexOf(first) + 1;
        popups["Model" + target].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 8);
        check(model.Settings.Model.SelectedCustomAssistant == first && Find<ChatCustomAssistantSelector>(shell, "Assistant")?.SelectedItem == first,
            "the More menu and the native chat assistant selector share one selection");
        check(root.Input.Draft.Text == "保留草稿" && offline.Requests == count && !native.IsVisible,
            "using the menus never submitted or replaced the draft or exposed the hidden window");
        check(!popups.ContainsKey("SendStrategy1"), "the model menu has no immediate shortcut");
        root.Input.Draft.Text = string.Empty;
        shell.Refresh();
        await Pump(host, 8);
        await Show("Prompts", "SendStrategy2", "menu-one-click");
        var pick = popups["Strategy2"];
        var direct = popups["SendStrategy2"];
        pick.Focus();
        KeyPress(pick, Key.Right);
        await Pump(host, 2);
        check(direct.IsKeyboardFocusWithin, "right arrow focuses an explicit one-click send beside a draft action");
        KeyPress(direct, Key.Down);
        await Pump(host, 2);
        check(popups["Strategy3"].IsKeyboardFocusWithin, "vertical navigation skips direct send buttons");
        root.Input.Draft.Text = "New text";
        direct.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Pump(host, 6);
        check(offline.Requests == count && root.Input.Draft.Text == "New text" && model.SelectedStrategy is null,
            "a newly typed draft invalidates pending one-click submission");
        await Show("Prompts", "Strategy2", "menu-no-quick-send");
        check(!popups.ContainsKey("SendStrategy2"), "one-click controls disappear when the draft contains text");
        KeyPress(popups["Strategy2"], Key.Escape);
        root.Input.Draft.Text = string.Empty;
        shell.Refresh();
        await Pump(host, 8);
        await Show("Prompts", "SendStrategy2", "menu-summarize");
        popups["SendStrategy2"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Wait(host, () => offline.Requests > count && !root.IsBusy, "summary shortcut", 16000);
        check(offline.Requests == count + 1 && !native.IsVisible && root.Input.Draft.Attachments.Count == 0,
            "one click sends the selection exactly once through the real host without revealing full chat");
        shell.Dismiss(false);
        model.Settings.Model.CustomAssistants.Remove(first);
        model.Settings.Model.CustomAssistants.Remove(selected);
    }
}
