using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.Harness;
using Everywhere.I18N;
using Everywhere.Modding;
using Everywhere.Modding.Testing;
using Everywhere.ViewModels;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Opt-in checks against two real, hash-pinned published packages in an empty test profile.</summary>
internal static class CompanionChecks
{
    private const string FavoriteColor = "#146C94";

    public static async Task LoadAsync(IModTestContext host, string zip, Action<bool,string> check, bool examples = false)
    {
        var services = host.Services;
        var settings = services.GetRequiredService<Settings>();
        settings.ChatWindow.AutomaticallyGenerateTitle = false;
        services.GetRequiredService<ChatWindow>().IsWindowPinned = true;
        BubbleChecks.AddAssistant(settings, Tr.Of("海岸向导", "Coast Guide"));
        await File.WriteAllTextAsync(Path.Combine(host.GetModDataDirectory(ChatBridge.InsightsId), "settings.json"),
            """{"Version":"1.0.0","ShowSidebar":true,"AutoOpenSidebar":false,"EnableContextCommand":true}""");
        if (!examples)
        {
            await File.WriteAllTextAsync(Path.Combine(host.GetModDataDirectory(HostChecks.Id), "settings.json"),
                """{"Version":"1.0.0","FrameletDraftView":2,"ImageView":0,"FrameletSendView":1}""");
            // Exercise the standard history picker and a genuine on-disk favorite, with no desktop reads.
            var saved = Directory.CreateDirectory(Path.Combine(host.GetModDataDirectory(ChatBridge.FrameletId), "clipboard-favorites"));
            var value = System.Text.Encoding.UTF8.GetBytes(FavoriteColor);
            await File.WriteAllBytesAsync(Path.Combine(saved.FullName, $"t{Convert.ToHexString(SHA256.HashData(value))}.txt"), value);
        }
        using var releases = JsonDocument.Parse(await File.ReadAllBytesAsync("tests/fixtures/companions.json"));
        foreach (var pin in releases.RootElement.EnumerateArray())
        {
            var id = pin.GetProperty("id").GetString()!;
            var version = pin.GetProperty("version").GetString()!;
            var expected = pin.GetProperty("sha256").GetString()!;
            var file = Path.GetFullPath($"artifacts/downloads/{id}-{version}.zip");
            await using (var stream = File.OpenRead(file))
            {
                if (Convert.ToHexStringLower(await SHA256.HashDataAsync(stream)) != expected)
                    throw new InvalidDataException("Unexpected companion release checksum for " + id);
            }
            await ImportAsync(id, file);
        }
        await ImportAsync(HostChecks.Id, zip);
        await Pump(host, 10);
        async Task ImportAsync(string id, string file)
        {
            var op = await host.ModManager.ImportZipAsync(file);
            check(host.Mods.IsAvailable(id), $"{id} activated in one isolated host ({op.Status})");
            if (host.Mods.IsAvailable(id)) return;
            foreach (var diagnostic in op.Diagnostics) Console.WriteLine(diagnostic);
            throw new InvalidOperationException(id + " did not start");
        }
    }

    public static async Task RunAsync(IModTestContext host, OfflineDesktop desktop, string zip, string output, Action<bool,string> check)
    {
        await LoadAsync(host, zip, check);
        var attachments = new List<ModAttachment>();
        await ExerciseAsync(host, desktop, output, check, attachments);
        await Pump(host,10);
        var stopped = await WithRendering(host.ModManager.SetEnabledAsync(HostChecks.Id, false));
        foreach (var message in stopped.Diagnostics) Console.WriteLine(message);
        await Pump(host);
        check(stopped.Status == ModOperationStatus.Applied && StillMounted(host) && host.Mods.IsAvailable(ChatBridge.FrameletId) && host.Mods.IsAvailable(ChatBridge.InsightsId),
            $"disabling Chatlet leaves both independent mods active and mounted ({stopped.Status})");
        WorkspaceChecks.CheckRemaining(host.Services.GetRequiredService<ChatWindow>(), HostChecks.Id, check);
        var saved = await AttachmentRoundTrip.SaveAsync(host, attachments, check);
        foreach (var id in new[] { HostChecks.Id, ChatBridge.FrameletId, ChatBridge.InsightsId })
        {
            var op = await host.ModManager.UninstallAsync(id);
            check(op.Status == ModOperationStatus.Applied && !host.Mods.IsAvailable(id) && !host.ModManager.IsRestartRequired,
                $"{id} uninstalls cleanly after joint usage ({op.Status})");
            foreach (var diagnostic in op.Diagnostics) Console.WriteLine(diagnostic);
            if (id != HostChecks.Id)
            {
                await Pump(host, 12);
                WorkspaceChecks.CheckRemaining(host.Services.GetRequiredService<ChatWindow>(), id, check);
            }
        }
        await saved.VerifyAfterUnloadAsync(host, check);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool StillMounted(IModTestContext host)
    {
        var chat = host.Services.GetRequiredService<ChatWindow>();
        return Entry(chat) is null && chat.GetVisualDescendants().OfType<ToggleButton>().Any(t => t.Name == "ContextInsightOpen");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task ExerciseAsync(IModTestContext host, OfflineDesktop desktop, string output, Action<bool,string> check, List<ModAttachment> attachments)
    {
        using var opened = new RoutingChecks();
        var chat = host.Services.GetRequiredService<ChatWindow>();
        var model = chat.ViewModel;
        var main = host.Services.GetRequiredService<MainViewModel>();
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var manager = model.ChatContextManager;
        var initial = manager.CreateChat(false);
        initial.Input.Draft.Text = "Untouched";
        chat.Show();
        await Pump(host,5);
        chat.SizeToContent = SizeToContent.Manual;
        chat.PlatformImpl!.Resize(new Size(1110, 727), WindowResizeReason.User);
        await Pump(host,20);
        ToggleButton? Insights() => chat.GetVisualDescendants().OfType<ToggleButton>().SingleOrDefault(t => t.Name == "ContextInsightOpen");
        check(Entry(chat) is not null && Insights() is not null && main.Items.Any(i => i.Tag as string == ChatBridge.FrameletId),
            "the two title actions and Framelet’s route coexist");
        await HandoffAsync(host, true, "Please describe the lighthouse.");
        await Pump(host,24);
        var draft = manager.Current;
        var shell = opened.Bubble ?? throw new InvalidOperationException("Missing Chatlet window for Framelet");
        check(shell.IsVisible && !chat.IsVisible && Find<Control>(shell, "Capsule") is not null && draft != initial && draft.Data.Metadata.IsTemporary &&
            draft.Input.Draft.Text == "Please describe the lighthouse." && draft.Input.Draft.Attachments.Single() is FileAttachment { IsImage: true } &&
            initial.Input.Draft.Text == "Untouched" && transport.Requests == 0, "Framelet’s real draft opens a capsule without sending or replacing old input");
        await HoldAsync(host, shell, chat, "Capsule", output, check);
        var usesNativeVision = main.Items.Single(i => i.Tag as string == ChatBridge.FrameletId).Route!.GetType().Assembly
            .GetType("Posyra.Framelet.Services.FrameletImages") is not null;
        if (usesNativeVision) await CapturePixelsAsync(host, desktop, shell, chat, "Capsule", output, check);
        KeyPress(shell, Key.M, primary | KeyModifiers.Shift);
        await Pump(host,24);
        check(Find<ChatTextEditor>(shell,"Editor")?.Text == draft.Input.Draft.Text && Find<ChatAttachmentItemsControl>(shell,"Attachments")?.ItemsSource?.Cast<object>().Count() == 1,
            "opening a Framelet draft retains both the text and picture");
        if (usesNativeVision) await CapturePixelsAsync(host, desktop, shell, chat, "Editor", output, check);
        if (usesNativeVision) transport.Reasoning = Tr.Of("查看海湾东侧的灯塔。", "Checking the eastern edge of the bay.");
        await HandoffAsync(host, false, "Where is the lighthouse?");
        await Pump(host,24);
        var sent = manager.Current;
        check(sent != draft && shell.IsVisible && !chat.IsVisible && sent.Data.SelectedTurns.Count == 1 && Find<Button>(shell, "Usage")?.IsEffectivelyVisible == true &&
              transport.Requests == 1 && transport.Received?.Contents.OfType<Microsoft.Extensions.AI.DataContent>().SingleOrDefault()?.MediaType == "image/png" &&
              TurnContent.Read(sent.Data.SelectedTurns[^1]).Answer() == OfflineModel.Answer, "the image sent by Framelet reaches one vision request, then opens a bubble");
        check(Find<Button>(shell, "Retry")?.IsEffectivelyVisible != true,
            "a direct Framelet image question never offers plain text regeneration");
        if (usesNativeVision)
        {
            check(TurnContent.Read(sent.Data.SelectedTurns[^1]).HasReasoning && shell.GetVisualDescendants()
                .OfType<ChatPresentationRowPresenter>().Any(p => p.Content is ProcessSummaryPresentationRow or ActivityGroupPresentationRow or ReasoningActivityItemPresentationRow),
                "an actual Framelet image reply exposes the host reasoning controls inside the bubble");
            Save((Control)shell.Content!, output, "image-reasoning");
            var summary = shell.GetVisualDescendants().OfType<ChatPresentationRowPresenter>()
                .FirstOrDefault(row => row.Content is ProcessSummaryPresentationRow);
            if (summary?.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault() is { } expand)
                Click(shell, expand);
            await Pump(host, 25);
            foreach (var group in sent.Presentation.Rows.OfType<ActivityGroupPresentationRow>().ToArray())
            {
                group.IsExpanded = true;
                foreach (var item in group.Items) item.IsExpanded = true;
            }
            foreach (var item in sent.Presentation.Rows.OfType<ActivityItemPresentationRow>().ToArray()) item.IsExpanded = true;
            await Pump(host, 30);
            check(transport.Reasoning is { } analysis && shell.GetVisualDescendants().OfType<SelectableTextBlock>()
                    .Any(t => t.IsEffectivelyVisible && t.Text?.Contains(analysis, StringComparison.Ordinal) == true) &&
                  !chat.IsVisible && transport.Requests == 1,
                "an explicit expand shows the supplied image reasoning text without replaying the request or opening full chat");
            Save((Control)shell.Content!, output, "image-reasoning-open");
            if (summary?.Content is ProcessSummaryPresentationRow row) row.IsExpanded = false;
            await Pump(host, 18);
        }
        var meter = Find<Button>(shell, "Meter");
        var enhanced = meter is { IsEffectivelyVisible: true } && Find<Panel>(meter, "ProjectedMeter") is not null &&
            meter.GetVisualDescendants().OfType<Control>().Count(c => c.Name == "ContextInsightBubbleMeter") == 1;
        check(enhanced, "the official projector mounts exactly one live Context Insight meter");
        if (enhanced)
        {
            check(meter!.TranslatePoint(default, shell) is { } p && p.X > shell.Bounds.Width * .48 && p.Y > shell.Bounds.Height * .5,
                "the real live composition ring is beside Send at the bottom right");
            var probe = new ChatBridge(chat, new ChatletSettings(), host.Mods.IsAvailable, _ => { });
            check(probe.FrameAction("probe") && !probe.FrameAction("send") && !probe.FrameAction("unknown"),
                "Framelet advertises its UI with no arbitrary send or string commands");
            bool stale = false;
            WeakReferenceMessenger.Default.Send(Tuple.Create(Guid.NewGuid(), "framelet.draft.full", new Action(() => stale = true)), Companions.Present);
            check(!stale && shell.IsVisible && !chat.IsVisible, "stale chat identifiers cannot steal the current window");
            editorDraft("Inspect without losing this draft");
            await Pump(host, 10);
            Save((Control)shell.Content!, output, "linked-bubble");
            await ProjectionChecks.ProjectAsync(host, chat, shell, check);
            check(probe.FrameAction("can-attach"), "the companion advertises capture-to-draft actions");
            await HistoryAsync(host, shell, chat, check);
            attachments.Add(await HistoryAttachmentAsync(host, shell, chat, output, check));
            await PinAsync(host, shell, Find<Button>(shell, "PinReply")!, output, "answer-pin", text => text == OfflineModel.Answer, check);
            Click(shell, meter!);
            await Pump(host, 24);
            check(!chat.IsVisible && shell.IsVisible && Find<Control>(shell, "Insights")?.IsEffectivelyVisible == true &&
                shell.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "ContextInsightBubbleDetails" && c.IsEffectivelyVisible),
                "the ring opens the real multi-tab Context Insight surface without revealing full chat");
            Save((Control)shell.Content!, output, "linked-insights");
            var usagePin = shell.GetVisualDescendants().OfType<Button>().Single(b =>
                Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "ContextInsight.PinUsage" && b.IsEffectivelyVisible);
            await PinAsync(host, shell, usagePin, output, "usage-pin", text => text.Contains("tokens") && !text.Contains("Inspect without") &&
                !text.Contains(OfflineModel.Answer), check);
            var addUsage = shell.GetVisualDescendants().OfType<Button>().Single(b =>
                Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "ContextInsight.AttachUsage");
            addUsage.BringIntoView();
            await Pump(host, 12);
            Click(shell, addUsage);
            await Pump(host, 10);
            KeyPress(shell, Key.Escape);
            await Pump(host, 22);
            var draftWithUsage = manager.Current.Input.ActiveDraft;
            var snapshot = draftWithUsage.Attachments.OfType<ModAttachment>().SingleOrDefault();
            check(snapshot is { TypeId: "posyra.context-insight:usage" } && shell.GetVisualDescendants().OfType<ModAttachmentContentHost>()
                    .Any(c => c.Attachment == snapshot && c.Child != c.FallbackContent) && !chat.IsVisible,
                "the inspector attaches a numeric snapshot in the bubble without opening full chat");
            if (snapshot is not null)
            {
                draftWithUsage.RemoveAttachment(snapshot);
                attachments.Add(snapshot);
            }
            await Pump(host, 8);
            check(Find<ChatTextEditor>(shell, "Editor") is { Text: "Inspect without losing this draft", IsEffectivelyVisible: true },
                "Escape returns from a detail sheet and keeps the draft");
            await HoldAsync(host, shell, chat, "Editor", output, check);
            IDisposable? hidden = null;
            WeakReferenceMessenger.Default.Send(Tuple.Create("framelet.capture", new Action<IDisposable>(handle => hidden = handle)), Companions.Conceal);
            check(!shell.IsVisible && !chat.IsVisible && hidden is not null, "Framelet temporarily excludes both chat views from the captured pixels");
            hidden?.Dispose(); hidden = null;
            await Pump(host, 24);
            if (shell.IsVisible) Save((Control)shell.Content!, output, "capture-restored");
            check(shell.IsVisible && !chat.IsVisible && Find<ChatTextEditor>(shell,"Editor")?.Text == "Inspect without losing this draft",
                $"capture cancellation restores the same draft without flashing the main window (chat={chat.IsVisible}, shell={shell.IsVisible}, capsule={Find<Control>(shell, "Capsule") is not null}, draft={model.ChatInputAreaText?.Length}, input={Find<ChatTextEditor>(shell, "Editor")?.Text?.Length})");
            KeyPress(shell, Key.I, primary | KeyModifiers.Shift);
            await Pump(host, 24);
            Click(shell, Find<Button>(shell, "Insights.Full")!);
        }
        else Click(shell, Find<Button>(shell, "Usage")!);
        void editorDraft(string value) => Find<ChatTextEditor>(shell, "Editor")!.Text = value;
        await Pump(host, 24);
        check(chat.IsVisible && !shell.IsVisible && Insights()?.IsChecked == true && manager.Current == sent &&
            chat.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "ContextInsightDrawer" && c.IsEffectivelyVisible),
            "clicking the bubble mark opens the real Context Insight drawer in the original thread");
        Save((Control)chat.Content!,output,"companions");
        await ProjectionChecks.SidebarsAsync(host, chat, shell, check);
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host,22);
        var editor = Find<ChatTextEditor>(shell,"Editor")!;
        editor.Text = "/context timeline";
        await Pump(host, 8);
        var native = chat.FindControl<ChatInputArea>("ChatInputArea")!;
        check(native.Command != model.SendMessageCommand && native.Text == editor.Text, "Context Insight owns the optional exact command while the full chat is hidden");
        check(Avalonia.Automation.AutomationProperties.GetName(Find<Button>(shell, "Send")!)?.Contains(Tr.Of("洞察", "insight")) == true,
            "a local command changes the composer action before submission");
        Click(shell, Find<Button>(shell, "Send")!);
        await Pump(host,26);
        check((enhanced ? !chat.IsVisible && shell.IsVisible && Find<Control>(shell, "Insights")?.IsEffectivelyVisible == true : chat.IsVisible && !shell.IsVisible) && string.IsNullOrEmpty(model.ChatInputAreaText) && transport.Requests == 1 && sent.Data.SelectedTurns.Count == 1,
            "a local /context command executes without a second model request");
        if (enhanced) KeyPress(shell, Key.Escape);
        else KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Pump(host,22);
        editor = Find<ChatTextEditor>(shell, "Editor")!;
        editor.Text = "/context overview";
        await Pump(host,6);
        {
            var revealed = false;
            var probe = new ChatBridge(chat, new ChatletSettings(), host.Mods.IsAvailable, intent => revealed = intent == Intent.Full);
            probe.Submit(alternate: true);
            await Pump(host,5);
            check(revealed && string.IsNullOrEmpty(model.ChatInputAreaText) && transport.Requests == 1,
                "even an alternate send gesture cannot forward a mounted local command to the provider");
        }
        editor.Text = "A normal draft";
        await Pump(host);
        await AttachAsync(host, desktop, shell, chat, output, check);
        KeyPress(shell, Key.B, primary | KeyModifiers.Shift);
        await Pump(host,20);
        await ProjectionChecks.StartersAsync(host, chat, shell, output, check);
        await WorkspaceChecks.RunAsync(host, chat, shell, output, check);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task HoldAsync(IModTestContext host, Window shell, ChatWindow chat, string name, string output, Action<bool, string> check)
    {
        var surface = Find<Control>(shell, name);
        var position = shell.Position;
        IDisposable? hold = null;
        WeakReferenceMessenger.Default.Send(Tuple.Create("framelet.capture.visible", new Action<IDisposable>(lease => hold = lease)), Companions.Conceal);
        try
        {
            using var picker = new CapturePicker();
            picker.Show();
            Click(picker, (Control)picker.Content!);
            await Pump(host, 15);
            check(hold is not null && !chat.IsVisible && shell.IsVisible && shell.Position == position && surface is { IsEffectivelyVisible: true } &&
                Find<Control>(shell, name) == surface, $"Framelet can capture the stationary {name} despite focus loss and a picker press");
            Save((Control)shell.Content!, output, "frozen-" + name);
        }
        finally { hold?.Dispose(); hold?.Dispose(); }
    }

    // Drive the installed Framelet history window and its public editor route in the isolated
    // desktop. Only synthetic text and pixels travel through the headless clipboard.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task HistoryAsync(IModTestContext host, Window shell, ChatWindow chat, Action<bool, string> check)
    {
        var main = host.Services.GetRequiredService<MainViewModel>();
        var assembly = main.Items.Single(i => i.Tag as string == ChatBridge.FrameletId).Route!.GetType().Assembly;
        Type Get(string name) => assembly.GetType("Posyra.Framelet." + name, true)!;
        var editor = Find<ChatTextEditor>(shell, "Editor")!;
        var before = editor.Text!;
        var manager = chat.ViewModel.ChatContextManager;
        var source = manager.CaptureNavigationSnapshot();
        var preferences = Activator.CreateInstance(Get("Services.FrameletSettings"))!;
        await using var shelf = (IAsyncDisposable)Activator.CreateInstance(Get("Services.ClipboardShelf"),
            shell.Clipboard!, preferences, host.DataDirectory, new Func<long?>(() => 1), new Func<bool>(() => false), null)!;
        shelf.GetType().GetMethod("Configure")!.Invoke(shelf, null);
        var history = shelf.GetType().GetProperty("History")!.GetValue(shelf)!;
        var field = editor.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
        var draft = manager.Current.Input.ActiveDraft;
        var attachments = draft.Attachments.ToArray();
        async Task<bool> ChooseAsync(object sample)
        {
            history.GetType().GetMethod("Remember")!.Invoke(history, [sample]);
            shell.Activate();
            editor.Focus();
            await Pump(host, 8);
            field.Select(3, 4);
            using var destination = (IDisposable?)Get("Platform.PasteTarget").GetMethod("ForEditor", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [shell, shell.FocusManager!.GetFocusedElement(), manager]);
            check(destination is not null && editor.IsKeyboardFocusWithin,
                $"the selected bubble owns its native paste target ({shell.FocusManager?.GetFocusedElement()?.GetType().Name})");
            using var hold = (IDisposable?)Get("Services.ChatletBridge").GetMethod("BeginHistory", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            var picker = (Window)Activator.CreateInstance(Get("Views.ClipboardPicker"), shelf, preferences,
                Enum.Parse(Get("Views.ClipAction"), "Paste"), null, null, null)!;
            try
            {
                picker.Show(shell);
                await Pump(host, 12);
                var row = picker.GetVisualDescendants().OfType<Button>().Single(b =>
                    Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Framelet.HistoryRow.0");
                Click(picker, row);
                var result = (Task)picker.GetType().GetProperty("Completion")!.GetValue(picker)!;
                await result.WaitAsync(TimeSpan.FromSeconds(3));
                var choice = result.GetType().GetProperty("Result")!.GetValue(result)!;
                var selected = choice.GetType().GetProperty("Item")!.GetValue(choice)!;
                check(hold is not null && !picker.IsVisible && shell.IsVisible && !chat.IsVisible && ReferenceEquals(sample, selected) &&
                    ReferenceEquals(editor, Find<ChatTextEditor>(shell, "Editor")) && editor.Text == before,
                    "clicking a real history row leaves the active bubble and composer intact");
                var write = (Task)shelf.GetType().GetMethod("WriteAsync")!.Invoke(shelf, [selected, CancellationToken.None])!;
                await write;
                var receipt = write.GetType().GetProperty("Result")!.GetValue(write)!;
                bool Current() => (bool)shelf.GetType().GetMethod("IsCurrent")!.Invoke(shelf, [receipt])!;
                Task<bool> Verify(CancellationToken token) => (Task<bool>)shelf.GetType().GetMethod("MatchesAsync")!.Invoke(shelf, [receipt, token])!;
                return destination is not null && await (Task<bool>)destination.GetType().GetMethod("PasteAsync")!.Invoke(destination,
                    [new Func<bool>(Current), new Func<CancellationToken, Task<bool>>(Verify), CancellationToken.None, true, selected, host.Services])!;
            }
            finally { if (picker.IsVisible) picker.Close(); }
        }

        try
        {
            var sample = Get("Core.Clip").GetMethod("Plain")!.Invoke(null, ["clipboard fixture", null])!;
            var sent = await ChooseAsync(sample);
            await Pump(host, 10);
            check(sent && manager.CaptureNavigationSnapshot() == source && editor.Text == before[..3] + "clipboard fixture" + before[7..] &&
                draft.Text == editor.Text && editor.IsKeyboardFocusWithin, "verified paste replaces only the selected text in the original floating draft");
            editor.Text = before;
            using var pixels = new SKBitmap(90, 61);
            pixels.Erase(new SKColor(24, 151, 168));
            var picture = Get("Core.Clip").GetMethod("Picture")!.Invoke(null, [pixels, null, CancellationToken.None])!;
            var pasted = await ChooseAsync(picture);
            check(pasted && draft.AttachmentsSource.Count == attachments.Length + 1 && draft.AttachmentsSource.Items.Last() is FileAttachment { IsImage: true },
                "a selected picture is already attached once when the single paste operation returns");
            await Pump(host, 14);
            check(manager.CaptureNavigationSnapshot() == source && draft.Text == before && draft.AttachmentsSource.Count == attachments.Length + 1 &&
                editor.IsKeyboardFocusWithin && field.SelectionStart == 3 && field.SelectionLength == 4,
                "image paste retains the selection and draft without a delayed second attachment");
        }
        finally
        {
            foreach (var image in draft.AttachmentsSource.Items.OfType<FileAttachment>().Where(a => !attachments.Contains(a)).ToArray())
                draft.RemoveAttachment(image);
            editor.Text = before;
        }
        await Pump(host, 8);
    }

    private static async Task AttachAsync(IModTestContext host, OfflineDesktop desktop, Window shell, ChatWindow chat,
        string output, Action<bool, string> check)
    {
        var draft = chat.ViewModel.ChatContextManager.Current.Input.ActiveDraft;
        var text = draft.Text;
        var count = draft.AttachmentsSource.Count;
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = transport.Requests;
        Window? editor = null;
        var commands = new Dictionary<string, Button>();
        using var loaded = Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
        {
            if (Avalonia.Automation.AutomationProperties.GetAutomationId(button) is { } id && id.StartsWith("Chatlet.Menu.Framelet.", StringComparison.Ordinal))
                commands[id["Chatlet.Menu.Framelet.".Length..]] = button;
        }, RoutingStrategies.Direct, true);
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.GetType().Name == "EditorWindow") editor = window;
        }, RoutingStrategies.Direct, true);
        desktop.ComposeScreen = screen =>
        {
            var image = new SKBitmap(screen.Width, screen.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            image.Erase(new SKColor(30, 130, 115));
            return image;
        };
        try
        {
            Click(shell, Find<Button>(shell, "Add")!);
            await Pump(host, 16);
            check(new[] { "ask", "capture", "scroll", "attach", "attach-scroll", "clipboard" }.All(commands.ContainsKey),
                "the bubble offers both attachment commands without replacing Framelet’s existing actions");
            var menu = commands["attach"].GetVisualAncestors().OfType<Border>().Single(b =>
                Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Chatlet.Menu.Frame");
            Save(menu, output, LocaleManager.CurrentLocale == LocaleName.En ? "framelet-actions" : "framelet-actions.zh-Hans", 2);
            commands["attach"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(host, () => editor?.IsVisible == true, "annotation window for the present draft", 9000);
            await Pump(host, 8);
            var begin = new Point(120, 104);
            var end = new Point(510, 384);
            var crop = editor ?? throw new InvalidOperationException("Missing capture editor");
            crop.MouseMove(begin);
            crop.MouseDown(begin, MouseButton.Left);
            crop.MouseMove(end, RawInputModifiers.LeftMouseButton);
            crop.MouseUp(end, MouseButton.Left);
            await Pump(host, 10);
            check(draft.AttachmentsSource.Count == count && draft.Text == text, "the new crop waits for explicit confirmation");
            KeyPress(crop, Key.Enter);
            await Wait(host, () => draft.AttachmentsSource.Count > count, "the confirmed image in the original bubble draft", 9000);
            await Pump(host, 18);
            check(!crop.IsVisible && chat.ViewModel.ChatContextManager.Current.Input.ActiveDraft == draft &&
                draft.Text == text && draft.AttachmentsSource.Count == count + 1 && draft.AttachmentsSource.Items.Last() is FileAttachment { IsImage: true } &&
                transport.Requests == requests, "confirming the bubble action appends one image to the same unsent draft");
        }
        finally
        {
            if (editor?.IsVisible == true) editor.Close();
            desktop.ComposeScreen = null;
        }
    }

    private static async Task<ModAttachment> HistoryAttachmentAsync(IModTestContext host, Window shell, ChatWindow chat,
        string output, Action<bool, string> check)
    {
        var draft = chat.ViewModel.ChatContextManager.Current.Input.ActiveDraft;
        var text = draft.Text;
        var clipboard = shell.Clipboard!;
        var before = await clipboard.TryGetTextAsync();
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var requests = transport.Requests;
        Window? picker = null;
        Button? action = null;
        using var loaded = Control.LoadedEvent.AddClassHandler<Button>((button, _) =>
        {
            if (Avalonia.Automation.AutomationProperties.GetAutomationId(button) == "Chatlet.Menu.Framelet.attach-history") action = button;
        }, RoutingStrategies.Direct, true);
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.GetType().Name == "ClipboardPicker") picker = window;
        }, RoutingStrategies.Direct, true);
        var editor = Find<ChatTextEditor>(shell, "Editor")!;
        var field = editor.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
        shell.Activate();
        editor.Focus();
        await Pump(host, 8);
        field.Select(2, 3);
        Click(shell, Find<Button>(shell, "Add")!);
        await Wait(host, () => action is { IsEffectivelyVisible: true }, "history attachment command");
        action!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Wait(host, () => picker is { IsVisible: true }, "history picker for the original draft");
        await Pump(host, 10);
        var row = picker!.GetVisualDescendants().OfType<Button>().First(b =>
            Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Framelet.HistoryRow.0");
        Click(picker!, row);
        await Wait(host, () => draft.Attachments.OfType<ModAttachment>().Any(), "the chosen favorite attached to the bubble draft");
        await Pump(host, 18);
        var attachment = draft.Attachments.OfType<ModAttachment>().Single();
        check(attachment is { TypeId: "posyra.framelet:clipboard", FallbackPrompt: FavoriteColor } && shell.IsVisible && !chat.IsVisible &&
            draft.Text == text && transport.Requests == requests && before == await clipboard.TryGetTextAsync() &&
            shell.GetVisualDescendants().OfType<ModAttachmentContentHost>().Any(c => c.Attachment == attachment && c.Child != c.FallbackContent),
            "the bubble renders a saved Framelet color while preserving the draft, request count and clipboard");
        check(shell.IsActive && editor.IsKeyboardFocusWithin && field.SelectionStart == 2 && field.SelectionLength == 3,
            "attaching a favorite returns keyboard focus and the original selection to the bubble");
        Save((Control)shell.Content!, output, "linked-history-attachment");
        draft.RemoveAttachment(attachment);
        await Pump(host, 10);
        return attachment;
    }

    // Composite only the test bubble into the in-memory automation display at
    // the instant Framelet actually asks the host for a screenshot. Inspect the
    // editor's unannotated source, independent of the lease/visibility checks.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task CapturePixelsAsync(IModTestContext host, OfflineDesktop desktop, Window shell,
        ChatWindow chat, string name, string output, Action<bool, string> check)
    {
        Window? editor = null;
        var received = 0;
        var visible = false;
        byte[]? expected = null;
        PixelSize area = default;
        var before = shell.Position;
        var capture = new ChatBridge(chat, new ChatletSettings(), host.Mods.IsAvailable, _ => { });
        using var listen = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) =>
        {
            if (w.GetType().Name == "EditorWindow") editor = w;
        }, RoutingStrategies.Direct, true);
        desktop.ComposeScreen = screen =>
        {
            received++;
            var raster = new SKBitmap(screen.Width, screen.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(raster);
            canvas.Clear(new SKColor(51, 69, 82));
            visible = shell.IsVisible && !chat.IsVisible && shell.Position == before && Find<Control>(shell, name) is { IsEffectivelyVisible: true };
            if (visible && shell.Content is Control view)
            {
                var size = PixelSize.FromSize(view.Bounds.Size, 1);
                using var shot = new RenderTargetBitmap(size, new Vector(96, 96));
                shot.Render(view);
                using var bitmap = new SKBitmap(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                shot.CopyPixels(new PixelRect(size), bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
                canvas.DrawBitmap(bitmap, 160, 108, new SKSamplingOptions(SKFilterMode.Nearest));
                canvas.Flush();
                area = size;
            }
            expected = SHA256.HashData(raster.GetPixelSpan());
            return raster;
        };
        try
        {
            check(capture.FrameAction("capture"), $"{name} dispatches a real Framelet capture");
            await Wait(host, () => editor?.IsVisible == true, "real Framelet editor over synthetic screen", 9000);
            await Pump(host, 3);
            var control = editor!.GetVisualDescendants().OfType<Control>().Single(c => c.GetType().Name == "PixelCanvas");
            using var snapshot = (SKImage)control.GetType().GetMethod("Snapshot")!.Invoke(control, null)!;
            using var pixels = new SKBitmap(snapshot.Width, snapshot.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (!snapshot.ReadPixels(pixels.Info, pixels.GetPixels(), pixels.RowBytes, 0, 0)) throw new IOException("No frozen pixels.");
            var same = expected is not null && SHA256.HashData(pixels.GetPixelSpan()).SequenceEqual(expected);
            var present = false;
            if (area.Width > 0 && area.Height > 0)
            {
                using var proof = snapshot.Subset(new SKRectI(160, 108, 160 + area.Width, 108 + area.Height));
                using var encoded = proof.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Path.Combine(output, "captured-" + name + ".png"), encoded.ToArray());
                present = pixels.GetPixel(160 + area.Width / 2, 108 + area.Height / 2) != new SKColor(51, 69, 82);
            }
            check(received == 1 && visible && same && present,
                $"the real Framelet frozen {name} matches the rendered screen byte-for-byte, with no full-chat window (received {received}, visible {visible}, same {same}, present {present}, {snapshot.Width}×{snapshot.Height})");
        }
        finally
        {
            desktop.ComposeScreen = null;
            editor?.Close();
            editor = null;
            await Pump(host, 10);
        }
    }

    private sealed class CapturePicker : Window, IDisposable
    {
        public CapturePicker() { Width = 120; Height = 88; Content = new Button { Content = "Pick" }; }
        public void Dispose() => Close();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task PinAsync(IModTestContext host, Window shell, Button button, string output, string name,
        Func<string, bool> verify, Action<bool, string> check)
    {
        Window? pin = null;
        using var listen = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) =>
        {
            if (w.GetType().Name == "PinWindow") pin = w;
        }, RoutingStrategies.Direct, true);
        check(button is { IsEffectivelyVisible: true }, name + " is available in the linked UI");
        if (button is null || !button.IsEffectivelyVisible) return;
        Click(shell, button);
        await Wait(host, () => pin?.IsVisible == true, name + " opens a real Framelet pin");
        await Pump(host, 21);
        var original = pin!.GetType().GetProperty("Original")!.GetValue(pin)!;
        var content = original.GetType().GetProperty("Text")!.GetValue(original) as string;
        check(content is not null && verify(content) && shell.IsVisible, name + " contains just the selected data and leaves the bubble in place");
        Save((Control)pin.Content!, output, name);
        pin.Close();
        pin = null;
        await Pump(host);
    }

    // This test-only adapter calls the installed Framelet assembly to build and send the fixture.
    // Chatlet.dll has no dependency on any third-party CLR type or reflection adapter.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static async Task HandoffAsync(IModTestContext host, bool draft, string prompt)
    {
        var main = host.Services.GetRequiredService<MainViewModel>();
        var assembly = main.Items.Single(i => i.Tag as string == ChatBridge.FrameletId).Route!.GetType().Assembly;
        Type Get(string name) => assembly.GetType("Posyra.Framelet." + name, true)!;
        var preferences = Activator.CreateInstance(Get("Services.FrameletSettings"))!;
        var delivery = ActivatorUtilities.CreateInstance(host.Services, Get("Services.AskEverywhere"), preferences);
        using var sample = (IDisposable)Get("Core.Pixels").GetMethod("Decode", [typeof(byte[])])!.Invoke(null, [File.ReadAllBytes("tests/fixtures/bay.png")])!;
        var picture = Get("Core.Clip").GetMethod("Picture", BindingFlags.Public | BindingFlags.Static)!;
        var pictureArgs = new object?[] { sample, null, CancellationToken.None };
        var clip = picture.Invoke(null, pictureArgs[..picture.GetParameters().Length]);
        var assistant = host.Services.GetRequiredService<Settings>().Model.SelectedCustomAssistant!;
        var question = Get("Services.Question").GetConstructors().Single();
        var args = new object?[] { prompt, Enum.Parse(Get("Services.ChatTarget"), "Temporary"), draft, assistant.Id, null, false };
        var request = question.Invoke(args[..question.GetParameters().Length]);
        var call = (Task)delivery.GetType().GetMethod("HandOffAsync")!.Invoke(delivery, [clip, request, CancellationToken.None])!;
        await call.WaitAsync(TimeSpan.FromSeconds(18));
        // Older Framelet packages owned the provider operation. Current packages hand it to the host.
        if (delivery.GetType().GetMethod("DrainAsync") is { } drain)
            await ((Task)drain.Invoke(delivery, null)!).WaitAsync(TimeSpan.FromSeconds(18));
        await Wait(host, () => !host.Services.GetRequiredService<IChatContextManager>().Current.IsBusy, "Framelet analysis", 20000);
    }
}
