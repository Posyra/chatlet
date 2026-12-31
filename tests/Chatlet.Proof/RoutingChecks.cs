using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.Configuration;
using Everywhere.Harness;
using Everywhere.I18N;
using Everywhere.Interop;
using Everywhere.Messages;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal sealed class RoutingChecks : IDisposable
{
    public Window? Bubble => _shell?.TryGetTarget(out var shell) == true ? shell : null;
    private WeakReference<Window>? _shell;
    private readonly IDisposable _opened;

    public RoutingChecks()
    {
        _opened = Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) =>
        {
            if (w.Name == "ChatletWindow") _shell = new(w);
        }, RoutingStrategies.Direct, true);
    }

    public static Button? Entry(ChatWindow chat) => chat.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.Name == "ChatletOpen");

    public static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("Expected a live, attached control.");
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    public static void KeyPress(Control control, Key key, KeyModifiers modifiers = default) =>
        control.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });

    [MethodImpl(MethodImplOptions.NoInlining)]
    public async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var chat = host.Services.GetRequiredService<ChatWindow>();
        var model = chat.ViewModel;
        var chats = model.ChatContextManager;
        var picker = (VirtualPicker)host.Services.GetRequiredService<IScreenSelectionService>();
        var transport = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var primary = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var s = model.Settings;
        s.ChatWindow.AutomaticallyGenerateTitle = false;
        s.ChatWindow.EnableVisualElementPickAnimation = false;
        s.ChatWindow.AlwaysStartNewChat = true;
        chat.IsWindowPinned = false;
        var blank = chats.CreateChat(false);
        blank.Input.Draft.Text = "A draft that must survive.";
        chat.Width = 810; chat.Height = 680;
        chat.Position = new PixelPoint(80, 100);
        chat.Show();
        await Pump(host, 10);
        // The host auto-sizes on Show until the platform has actually sent a user resize.
        chat.SizeToContent = SizeToContent.Manual;
        chat.PlatformImpl!.Resize(new Size(867,710), WindowResizeReason.User);
        chat.IsWindowPinned = true;
        await Pump(host, 7);
        var position = chat.Position;
        var original = chat.ClientSize;
        var initialPin = chat.IsWindowPinned;
        check(chat.IsVisible && Entry(chat) is { IsEffectivelyVisible: true }, "full chat retains all native controls and mounts one title-bar action");
        await SidebarControlsChecks.RunAsync(host, chat, this, output, check);
        var nativeText = chat.FindControl<ChatInputArea>("ChatInputArea")!.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().First();
        nativeText.Select(2, 5);
        Click(chat, Entry(chat)!);
        await Wait(host, () => Bubble?.IsVisible == true && !chat.IsVisible, "full chat → bubble");
        await Pump(host, 23);
        var shell = Bubble!;
        check(Find<ChatTextEditor>(shell, "Editor")?.Text == blank.Input.Draft.Text && chats.Current == blank,
            "switching does not trigger AlwaysStartNewChat");
        var bubbleText = Find<ChatTextEditor>(shell, "Editor")!.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().First();
        check(bubbleText.SelectionStart == 2 && bubbleText.SelectionLength == 5, $"a selected phrase crosses from full chat to the bubble ({bubbleText.SelectionStart}, {bubbleText.SelectionLength})");
        bubbleText.Select(9,4);
        KeyPress(shell, Key.B, primary | KeyModifiers.Shift);
        await Wait(host, () => chat.IsVisible && !shell.IsVisible && chat.Opacity == 1, "bubble → full chat");
        check(nativeText.SelectionStart == 9 && nativeText.SelectionLength == 4,
            $"the new selection returns to the full editor ({nativeText.SelectionStart}, {nativeText.SelectionLength})");
        check(chat.Position == position && chat.ClientSize == original && chat.IsWindowPinned == initialPin &&
            model.ChatInputAreaText == "A draft that must survive.", $"full chat pin, geometry and draft survive a return transition (position {position} → {chat.Position}, size {original} → {chat.ClientSize}, pin {initialPin} → {chat.IsWindowPinned}, draft {model.ChatInputAreaText?.Length})");
        KeyPress(chat, Key.B, primary | KeyModifiers.Shift);
        await Wait(host, () => shell.IsVisible && !chat.IsVisible, "title shortcut → bubble");
        await Pump(host,16);
        var inner = Find<ChatTextEditor>(shell,"Editor")!.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().First();
        inner.Select(14,0);
        inner.CaretOffset = 14;
        KeyPress(shell,Key.Escape);
        await Pump(host,22);
        check(Find<Control>(shell,"Capsule") is not null && shell.IsVisible, "first Escape folds to the capsule");
        KeyPress(shell,Key.M,primary|KeyModifiers.Shift);
        await Pump(host,24);
        check(Find<ChatTextEditor>(shell,"Editor")!.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().First().CaretOffset == 14,
            "reopening a released capsule restores an insertion point midway through a draft");
        KeyPress(shell,Key.Escape);
        await Pump(host,22);
        KeyPress(shell,Key.Escape);
        await Wait(host, () => !shell.IsVisible, "second Escape hides the capsule");
        chat.IsWindowPinned = false;
        var before = transport.Requests;
        var selection = new TextSelectionAttachment("We made it just before the tide turned.");
        var accepted = await model.SendTextSelectionMessageAsync(new UserChatMessage("Explain this line", [selection]), s.Model.SelectedCustomAssistant);
        var selectedChat = chats.Current;
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Wait(host, () => shell.IsVisible && !chat.IsVisible, "toolbar opens bubble");
        await Wait(host, () => !selectedChat.IsBusy, "toolbar answer", 18000);
        await Pump(host,23);
        var selectedAnswer = TurnContent.Read(selectedChat.Data.SelectedTurns[^1]);
        check(accepted && selectedChat != blank && blank.Input.Draft.Text == "A draft that must survive." &&
            selectedAnswer.Answer() == OfflineModel.Answer && transport.Requests == before + 1,
            $"selection admission displays the real host reply exactly once (requests {transport.Requests - before}, result {selectedAnswer.Answer().Length} chars, error {selectedAnswer.Error is not null})");
        Save((Control)shell.Content!, output, "host-selection", 2);
        var reveals = 0;
        void TrackOpen(object? sender, EventArgs e) => reveals++;
        chat.Opened += TrackOpen;
        var editor = Find<ChatTextEditor>(shell,"Editor")!;
        editor.Text = "What about the tide?";
        await Pump(host);
        check(selectedChat.Input.Draft.Text == editor.Text && model.ChatInputAreaText == editor.Text && Find<Button>(shell,"Send")!.IsEffectivelyEnabled,
            "bubble input goes directly to the live host view model");
        chat.Opened -= TrackOpen;
        check(shell.IsVisible && !chat.IsVisible && reveals == 0, $"typing never opens an unpinned native chat, even transiently ({reveals} reveals)");
        transport.Hold = true;
        var count = transport.Requests;
        try
        {
            Click(shell, Find<Button>(shell,"Send")!);
            await Wait(host, () => transport.Requests > count || selectedChat.Data.SelectedTurns.Count > 1 && !selectedChat.IsBusy, "accepted follow-up", 16000);
            await Pump(host,6);
            check(selectedChat.IsBusy && !selectedChat.Input.HasContent && selectedChat.Data.SelectedTurns.Count == 2 &&
                Find<Button>(shell,"Stop") is { IsEffectivelyVisible: true }, "one accepted follow-up clears only its own draft and offers Stop");
            KeyPress(shell,Key.B, primary | KeyModifiers.Shift);
            await Wait(host, () => chat.IsVisible && !shell.IsVisible, "switch while streaming");
            check(chats.Current == selectedChat && selectedChat.IsBusy && transport.Requests == count + 1, "switching never duplicates or cancels model work");
        }
        finally { transport.Hold = false; }
        await Wait(host, () => !selectedChat.IsBusy, "follow-up finish", 18000);
        await Pump(host, 10);
        check(TurnContent.Read(selectedChat.Data.SelectedTurns[^1]).Answer() == OfflineModel.Answer,
            "a response started in the bubble finishes in the same native thread");
        KeyPress(chat,Key.B,primary | KeyModifiers.Shift);
        await Pump(host,24);
        var redo = shell.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible &&
            Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Chatlet.Retry");
        transport.Response = "A different answer to the existing question.";
        var requestCount = transport.Requests;
        selectedChat.Input.Draft.Text = "Keep this for later";
        await Pump(host);
        Click(shell,redo);
        await Wait(host, () => transport.Requests > requestCount && !selectedChat.IsBusy, "native branch retry", 18000);
        await Pump(host,14);
        var turns = selectedChat.Data.SelectedTurns;
        check(turns.Count == 2 && transport.Requests == requestCount + 1 && TurnContent.Read(turns[^1]).Answer() == transport.Response &&
            selectedChat.Input.Draft.Text == "Keep this for later", "regeneration adds one alternate answer without replacing the draft or starting a new turn");
        Button Version(string which) => shell.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible &&
            Avalonia.Automation.AutomationProperties.GetAutomationId(b) == "Chatlet.Version." + which);
        Click(shell,Version("Previous"));
        await Pump(host,12);
        check(TurnContent.Read(selectedChat.Data.SelectedTurns[^1]).Answer() == OfflineModel.Answer,
            "the previous answer uses the host’s selected branch");
        Click(shell,Version("Next"));
        await Pump(host,12);
        check(TurnContent.Read(selectedChat.Data.SelectedTurns[^1]).Answer() == transport.Response && transport.Requests == requestCount + 1,
            "browsing a generated answer again makes no model requests");
        transport.Response = OfflineModel.Answer;
        KeyPress(shell, Key.B, primary | KeyModifiers.Shift);
        await Pump(host,23);
        var shot = chats.CreateChat(true);
        shot.Input.Draft.Text = "What is in this picture?";
        await Pump(host);
        await model.TakeScreenshotCommand.ExecuteAsync(null);
        await Pump(host, 25);
        check(chats.Current == shot && shot.Input.Draft.Attachments.SingleOrDefault() is FileAttachment { IsImage: true } &&
            shell.IsVisible && !chat.IsVisible && Find<ChatAttachmentItemsControl>(shell,"Attachments")?.ItemsSource?.Cast<object>().Count() == 1,
            "native screenshot completion selects the bubble and retains the question and attachment");
        var kept = shot.Input.Draft.Attachments.SingleOrDefault();
        picker.Cancel = true;
        await model.TakeScreenshotCommand.ExecuteAsync(null);
        picker.Cancel = false;
        await Pump(host,22);
        check(shell.IsVisible && chats.Current == shot && shot.Input.Draft.Attachments.Count == 1 && shot.Input.Draft.Attachments[0] == kept,
            "canceling capture returns to the original surface with no duplicate");
        KeyPress(shell,Key.B,primary|KeyModifiers.Shift);
        await Wait(host, () => chat.IsVisible && !shell.IsVisible, "return before element pick");
        await model.PickVisualElementCommand.ExecuteAsync(null);
        await Pump(host, 25);
        check(shell.IsVisible && !chat.IsVisible && chats.Current.Input.Draft.Attachments.OfType<VisualElementAttachment>().Any(),
            "the interactive element picker uses its own scene");
        var selected = chats.Current.Input.Draft.Attachments.OfType<VisualElementAttachment>().Last();
        var beforeSelection = chats.Current.Input.Draft.Attachments.Count;
        check(Find<Button>(shell, "Selection.Add")?.IsEffectivelyVisible == true, "a captured element offers another pick");
        Save((Control)shell.Content!, output, "element-bubble", 1.5);
        picker.Cancel = true;
        reveals = 0;
        chat.Opened += TrackOpen;
        Click(shell, Find<Button>(shell, "Selection.Add")!);
        await Pump(host, 30);
        picker.Cancel = false;
        check(!chat.IsVisible && shell.IsVisible && chats.Current.Input.Draft.Attachments.Count == beforeSelection &&
              chats.Current.Input.Draft.Attachments.Contains(selected), "canceling another pick retains each accepted attachment");
        chat.Opened -= TrackOpen;
        check(reveals == 0, $"picking from the bubble never materializes a second window ({reveals} reveals)");
        Click(shell, Find<Button>(shell, "Selection.Done")!);
        await Pump(host, 22);
        check(Find<Button>(shell, "Selection.Add")?.IsEffectivelyVisible == false && chats.Current.Input.Draft.Attachments.Contains(selected),
            "finishing a selection only dismisses its controls, never its contents");
        KeyPress(shell,Key.W,primary);
        await Pump(host,14);
        var framelet = chats.CreateChat(true);
        var file = new FileAttachment(new DirectLocaleKey("帧贴"), Path.GetFullPath("docs/images/intro.png"), "sample", "image/png");
        framelet.Input.Draft.AttachmentsSource.Add(file);
        framelet.Input.Draft.Text = "How could I crop this cover?";
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Pump(host,24);
        check(shell.IsVisible && !chat.IsVisible && framelet.Input.Draft.Attachments.Single() == file,
            "a Framelet draft uses the explicitly labeled image and never resends it");
        KeyPress(shell,Key.W,primary);
        await Pump(host,16);
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Pump(host,22);
        check(chat.IsVisible && !shell.IsVisible, "a previously handled attachment cannot hijack an unrelated open");
        await framelet.DispatchAsync(() =>
        {
            framelet.Data.StartTurn(new UserChatMessage("Frame question", [new FileAttachment(new DirectLocaleKey("Framelet"),
                Path.GetFullPath("docs/images/intro.png"), "sample2", "image/png")]));
            var answer = new AssistantChatMessage();
            answer.AddSpan(new AssistantChatMessageTextSpan("Test reply"));
            framelet.Data.Append(answer);
        });
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Pump(host, 26);
        check(shell.IsVisible && !chat.IsVisible && Find<ChatTextEditor>(shell,"Editor")?.Text == framelet.Input.Draft.Text,
            "a sent Framelet question routes even while the full window was already open");
        using (var cancel = new CancellationTokenSource())
        {
            var request = framelet.UserInterfaceBroker.HandleConsentRequestAsync(new DirectLocaleKey("Fixture approval"), null,
                Everywhere.Chat.Plugins.RequestConsentRememberMasks.AllowOnce, null, cancellationToken: cancel.Token);
            await Pump(host,14);
            check(!chat.IsVisible && shell.IsVisible && !request.IsCompleted && shell.GetVisualDescendants().OfType<ConsentDecisionCard>().Any(c => c.IsEffectivelyVisible),
                "the bubble shows the host consent card without granting a request");
            KeyPress(shell, Key.Escape);
            await Pump(host, 24);
            check(!request.IsCompleted && !chat.IsVisible && Find<Control>(shell, "Capsule") is not null,
                "folding pending consent neither accepts nor rejects it");
            Click(shell, Find<Control>(shell, "CapsuleGrip")!);
            await Pump(host, 24);
            check(!request.IsCompleted && shell.GetVisualDescendants().OfType<ConsentDecisionCard>().Any(c => c.IsEffectivelyVisible),
                "reopening restores the same undecided prompt");
            cancel.Cancel();
            try { await request; } catch (OperationCanceledException) { }
        }
        await Pump(host);
        await QuestionsAsync(host, shell, chat, framelet, output, check);
        check(!host.ModManager.IsRestartRequired, "the live session has no pending restart");
        check(shell.IsVisible, "deactivation test starts with a visible live bubble");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task QuestionsAsync(IModTestContext host, Window shell, ChatWindow chat, RootChatContext root, string output, Action<bool,string> check)
    {
        using var cancel = new CancellationTokenSource();
        var original = root.Input.Draft.Text;
        var question = root.UserInterfaceBroker.HandleAskQuestionAsync([new ChatPluginQuestion
        {
            Id = "walk", Question = "Which walk should I plan?", Options = [new() { Content = "Sea wall", Description = "The shortest path to the lighthouse" },
                new() { Content = "Dunes", Description = "A little longer, with views of the bay" }]
        }], cancel.Token);
        await Pump(host, 28);
        AskQuestionCard Card() => shell.GetVisualDescendants().OfType<AskQuestionCard>().Single(c => c.IsEffectivelyVisible);
        var card = Card();
        check(card.WrappedQuestions is [{ OptionWrappers.Count: 2 }] && !chat.IsVisible && !question.IsCompleted &&
            Find<ChatTextEditor>(shell,"Editor")?.IsEffectivelyVisible == false, "native option cards replace the editor in place");
        card.CurrentQuestion!.OptionWrappers[1].IsSelected = true;
        card.CurrentQuestion.FreeformText = "Before sunset";
        await Pump(host, 6);
        Save((Control)shell.Content!, output, "inline-question");
        KeyPress(shell, Key.Escape);
        await Pump(host, 24);
        Click(shell, Find<Control>(shell,"CapsuleGrip")!);
        await Pump(host, 25);
        card = Card();
        check(card.CurrentQuestion is { FreeformText: "Before sunset", OptionWrappers: [_, { IsSelected: true }] } && !question.IsCompleted,
            "unsubmitted option and free text survive a capsule round trip");
        Click(shell, Find<Button>(shell, "Full")!);
        await Wait(host, () => chat.IsVisible && !shell.IsVisible, "expand to the native question");
        await Wait(host, () => chat.GetVisualDescendants().OfType<AskQuestionCard>().Any(c => c.IsEffectivelyVisible), "native question card realization");
        var originalCard = chat.GetVisualDescendants().OfType<AskQuestionCard>().Single(c => c.IsEffectivelyVisible);
        check(!question.IsCompleted && originalCard.CurrentQuestion is { FreeformText: "Before sunset", OptionWrappers: [_, { IsSelected: true }] },
            "zooming to the full host carries the unsubmitted choices into its own card");
        Click(chat, Entry(chat)!);
        await Pump(host, 26);
        card = Card();
        var submit = card.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Command == card.NextPageCommand);
        Click(shell, submit);
        var answers = await question.WaitAsync(TimeSpan.FromSeconds(4));
        await Pump(host, 22);
        check(answers is [{ FreeText: "Before sunset", Selected: ["Dunes"] }] && root.Input.Draft.Text == original &&
            Find<ChatTextEditor>(shell,"Editor")?.IsEffectivelyVisible == true, "only the explicit host submit resolves the answer and restores the draft");
    }

    public void Dispose()
    {
        _opened.Dispose();
        _shell = null;
    }
}
