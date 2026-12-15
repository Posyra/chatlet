using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.Harness;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using Tabler.Avalonia;
using static Posyra.Chatlet.Proof.Tools;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Proof;

internal static class ActivityChecks
{
    internal static AssistantChatMessage Example(bool busy)
    {
        var text = Of("先对照日落时间和步行距离，再选一个能同时看见灯塔和海面的观景点。",
            "Compare sunset and walking times, then choose a spot with a clear view of both the lighthouse and the sea.");
        var assistant = new AssistantChatMessage { IsBusy = busy };
        assistant.AddSpan(new AssistantChatMessageReasoningSpan(text));
        var tool = new FunctionCallChatMessage(TablerIconKind.MapPin, new DirectLocaleKey(Of("查询步行路线", "Check walking directions")));
        tool.AddCall(new ToolCallRecord("walking_route", "fixture", "walk", new Dictionary<string,object?> { ["to"] = "Lighthouse" }));
        var result = Of("旧码头 → 白石海堤 → 灯塔，步行 18 分钟。", "Old pier → sea wall → lighthouse, 18 min on foot.");
        tool.DisplaySink.Add(new ChatPluginTextDisplayBlock(result));
        tool.AddResult(new ToolResultRecord("walking_route", "fixture", "walk", result));
        tool.FinishedAt = tool.CreatedAt.AddSeconds(2.6);
        assistant.AddSpan(new AssistantChatMessageFunctionCallSpan(tool));
        if (!busy) assistant.AddSpan(new AssistantChatMessageTextSpan(Of("从旧码头沿**白石海堤**往西走，大约 18 分钟就到灯塔。日落前半小时出发，正好赶上金色的海面。",
            "Follow the **sea wall** west from the old pier. It’s an 18-minute walk. Leave half an hour before sunset for the best light.")));
        return assistant;
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var settings = new ChatletSettings { Motion = MotionChoice.Off };
        var bridge = new ChatBridge(native, settings, _ => false, _ => { });
        var root = bridge.Manager.CreateChat(false);
        var assistant = Example(true);
        await root.DispatchAsync(() =>
        {
            root.Data.Metadata.Rename("灯塔漫步");
            root.Data.StartTurn(new UserChatMessage("沿海堤去灯塔要走多久？", []));
            root.Data.Append(assistant);
        });
        using var floating = new FloatingChat(bridge);
        floating.Present(ViewChoice.Bubble, AnchorChoice.Center, null, true);
        await Pump(host, 26);
        ChatPresentationRowPresenter[] Rows() => [.. floating.GetVisualDescendants().OfType<ChatPresentationRowPresenter>()];
        var group = Rows().Select(r => r.Content).OfType<ActivityGroupPresentationRow>().FirstOrDefault();
        check(group is not null && group.Items.Any(item => item is FunctionCallActivityItemPresentationRow) &&
            group.Items.Any(item => item is ReasoningActivityItemPresentationRow),
            "a running turn uses the host group with both reasoning and tool activity");
        Save((Control)floating.Content!, output, "activity-live", 1.5);
        if (group is not null) group.IsExpanded = true;
        await Pump(host, 22);
        check(Rows().Any(x => x.Content is FunctionCallActivityItemPresentationRow) && Rows().Any(x => x.Content is ReasoningActivityItemPresentationRow),
            "the expanded group realizes the native activity timeline");
        await root.DispatchAsync(() =>
        {
            assistant.AddSpan(new AssistantChatMessageTextSpan("沿**白石海堤**往西走，大约 18 分钟。"));
            assistant.IsBusy = false;
        });
        await Pump(host, 55);
        var summary = Rows().SingleOrDefault(x => x.Content is ProcessSummaryPresentationRow);
        var final = Rows().SingleOrDefault(x => x.Content is AssistantTextOutputPresentationRow);
        check(summary is not null && final is not null, "a completed turn offers the native expandable process above the final answer");
        Save((Control)floating.Content!, output, "activity-closed", 1.5);
        if (summary is not null) Click(floating, summary.GetVisualDescendants().OfType<ToggleButton>().First());
        await Pump(host, 25);
        if (Rows().SingleOrDefault(x => x.Content is ActivityGroupPresentationRow { IsExpanded: false }) is { } completed)
        {
            Click(floating, completed.GetVisualDescendants().OfType<Expander>().First().GetVisualDescendants().OfType<ToggleButton>().First());
            await Pump(host, 24);
        }
        var items = Rows().Select(x => x.Content).OfType<ActivityItemPresentationRow>().ToArray();
        foreach (var item in items) item.IsExpanded = true;
        await Pump(host, 30);
        Save((Control)floating.Content!, output, "activity-open", 1.5);
        check(Rows().Contains(final) && items.Any(item => item is FunctionCallActivityItemPresentationRow) &&
            floating.GetVisualDescendants().OfType<SelectableTextBlock>().Any(t => t.Text?.Contains("灯塔") == true || t.Text?.Contains("lighthouse") == true),
            "an explicit click reveals the host reasoning text and tool result while preserving the answer view");
        check(floating.GetVisualDescendants().OfType<ChatPluginDisplayBlockPresenter>().Any(c => c.IsEffectivelyVisible),
            "tool display blocks are hosted by Everywhere, not a stringified result");
        Find<ScrollViewer>(floating, "Feed")!.Offset = default;
        await Pump(host, 3);
        Click(floating, summary!.GetVisualDescendants().OfType<ToggleButton>().First());
        await Pump(host, 18);
        check(Rows().All(x => x.Content is not ActivityItemPresentationRow) && Rows().Contains(final), "collapsing returns to one final answer without duplicating it");
        floating.Dismiss(false);
        check(root.Presentation.Rows.Contains((ChatPresentationRow)final!.Content!) || root.Presentation.Rows.Any(r => r is AssistantTextOutputPresentationRow),
            "detaching the bubble does not dispose the native chat's projection");
    }
}
