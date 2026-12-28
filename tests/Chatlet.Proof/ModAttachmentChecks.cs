using Avalonia;
using Avalonia.Layout;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AvaloniaEdit;
using Everywhere.Chat;
using Everywhere.I18N;
using Everywhere.Modding.Abstractions;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Views;
using Tabler.Avalonia;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class ModAttachmentChecks
{
    public static async Task RunAsync(IModTestContext host, FloatingChat window, ChatBridge bridge, string output, Action<bool, string> check)
    {
        var registry = host.Services.GetRequiredService<IModAttachmentRegistry>();
        var owner = new Owner(host);
        var handler = new Handler();
        var attachment = new ModAttachment(new DirectLocaleKey("Sky blue"), registry.GetTypeId(owner, handler.LocalTypeId),
            TablerIconKind.Palette, payloadJson: "{\"private\":true}", fallbackPrompt: "Color #2394ED", deduplicationKey: "sky");
        var current = bridge.Current;
        var draft = current.Input.ActiveDraft;
        var text = draft.Text;
        var editor = Find<ChatTextEditor>(window, "Editor")!;
        var input = editor.GetVisualDescendants().OfType<TextEditor>().Single();
        input.Select(2, 4);
        var reloads = 0;
        editor.Loaded += (_, _) => reloads++;
        check(bridge.Model.TryAddAttachment(attachment) && !bridge.Model.TryAddAttachment(attachment) &&
            Scenes.Attachment(attachment, false) == Scene.File, "the host deduplicates a mod attachment and honors the file routing preference");
        window.Refresh();
        await Pump(host, 8);
        ModAttachmentContentHost[] Chips() => window.GetVisualDescendants().OfType<ModAttachmentContentHost>()
            .Where(c => c.Attachment == attachment).ToArray();
        var chip = Chips().Single();
        check(input.SelectionStart == 2 && input.SelectionLength == 4 && reloads == 0,
            "attaching a chip leaves the original editor and selection in place");
        check(!chip.IsReadOnly && chip.Child == chip.FallbackContent && chip.GetVisualDescendants().OfType<TextBlock>()
            .Any(t => t.Text == "Sky blue"), "a draft opens with a readable host fallback when the contributing mod is absent");
        await using (registry.Register(owner, handler))
        {
            await Pump(host, 5);
            var remove = Find<Button>(window, "Attachment.Remove")!;
            check(chip.Child is Content { Label: "Draft" } && remove.IsEffectivelyVisible && chip.Bounds.Width <= 172 &&
                chip.Bounds.Height <= 58 && remove.Bounds.Width > 0, "late handler registration renders a bounded editable chip beside a reachable remove button");
            var label = chip.GetVisualDescendants().OfType<TextBlock>().Single();
            check(label.TranslatePoint(default, chip) is { X: >= 0, Y: >= 0 } &&
                label.TranslatePoint(new Point(label.Bounds.Width, label.Bounds.Height), chip) is { } edge &&
                edge.X <= chip.Bounds.Width && edge.Y <= chip.Bounds.Height,
                $"oversized custom controls keep their label readable inside the chip ({label.TranslatePoint(default, chip)}, {label.Bounds.Size})");
            await Wait(host, () => !window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible &&
                (t.Text?.Contains("会话已切换") is true || t.Text?.Contains("Chat changed") is true)), "the earlier draft-switch notice to retire");
            Save((Control)window.Content!, output, "mod-attachment", 1.5);
        }
        await Pump(host, 5);
        check(handler.Active == 0 && handler.Restored && chip.Child == chip.FallbackContent && draft.Text == text,
            "unregistering restores the original size constraints before disposal and preserves the draft");
        Click(window, Find<Button>(window, "Attachment.Remove")!);
        await Pump(host, 5);
        check(draft.Attachments.Count == 0 && draft.Text == text && reloads == 0 && input.SelectionStart == 2 && input.SelectionLength == 4,
            "removing the fallback chip preserves draft text and selection as the composer collapses");
        await current.DispatchAsync(() =>
        {
            current.Data.StartTurn(new UserChatMessage("Palette", [attachment]));
            var answer = new AssistantChatMessage();
            answer.AddSpan(new AssistantChatMessageTextSpan("Blue."));
            current.Data.Append(answer);
        });
        await using (registry.Register(owner, handler))
        {
            window.Refresh();
            await Pump(host, 10);
            check(Chips() is [{ IsReadOnly: true, Child: Content { Label: "History" } }] && Find<Button>(window, "Attachment.Remove") is null,
                "a sent mod attachment reuses the handler in read-only mode without draft actions");
        }
        await Pump(host);
        check(handler.Active == 0 && Chips().All(c => c.Child == c.FallbackContent) && draft.Text == text,
            "unloading a contributor while reading its message releases the history view");
    }

    private sealed class Owner(IModTestContext host) : IModContext
    {
        public string ModId => "fixture.colors";
        public IServiceProvider Services => host.Services;
        public CancellationToken Stopping => default;
        public ModStopReason? StopReason => null;
        public IModCatalog Mods => host.Mods;
        public string InstallationDirectory => host.DataDirectory;
        public string DataDirectory => host.DataDirectory;
        public void Register(object resource) => throw new NotSupportedException();
    }

    private sealed class Handler : IModAttachmentHandler
    {
        public string LocalTypeId => "swatch";
        public int Active { get; set; }
        public bool Restored { get; set; } = true;
        public Control CreateContent(ModAttachment attachment, ModAttachmentViewContext viewContext) =>
            new Content(this, viewContext.IsReadOnly ? "History" : "Draft");
    }

    private sealed class Content : Border, IDisposable
    {
        public string Label { get; }
        private readonly Handler _handler;
        public Content(Handler handler, string label)
        {
            _handler = handler;
            handler.Active++;
            Label = label;
            MinWidth = Width = 800;
            MinHeight = 80;
            Child = new TextBlock { Text = label + " · Sky blue", HorizontalAlignment = HorizontalAlignment.Left };
        }
        public void Dispose()
        {
            _handler.Restored &= Width == 800 && MinWidth == 800 && MinHeight == 80 &&
                double.IsPositiveInfinity(MaxWidth) && double.IsPositiveInfinity(MaxHeight);
            _handler.Active--;
        }
    }
}
