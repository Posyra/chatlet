using DynamicData;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Everywhere.AI;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.I18N;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

internal static class BubbleChecks
{
    public static CustomAssistant AddAssistant(Settings settings, string name)
    {
        var assistant = new CustomAssistant
        {
            Name = name, IsToolCallEnabled = false,
            Configuration = new AdvancedAssistantConfiguration { ModelId = "example", InputModalities = Modalities.Text | Modalities.Image,
                OutputModalities = Modalities.Text, ContextLimit = 64000, OutputLimit = 2048 }
        };
        settings.Model.CustomAssistants.Add(assistant);
        settings.Model.SelectedCustomAssistant = assistant;
        return assistant;
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool,string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var settings = native.ViewModel.Settings;
        settings.ChatWindow.AutomaticallyGenerateTitle = false;
        var firstAssistant = AddAssistant(settings, "Lighthouse");
        var second = AddAssistant(settings, "Coast");
        var s = new ChatletSettings { Motion = MotionChoice.Off, HasHoverPeek = true, CapsuleStyle = CapsuleChoice.Topic };
        var action = Intent.Hide;
        var bridge = new ChatBridge(native, s, _ => false, intent => action = intent);
        foreach (var theme in new[] { ThemeChoice.Light, ThemeChoice.Dark })
        {
            s.Theme = theme;
            var kit = Kit.For(s);
            var root = bridge.Manager.CreateChat(true);
            root.Data.Metadata.Rename("海边的蓝调时刻");
            using var bubble = new BubbleView(bridge, kit);
            var win = new Window { Width = 386, Height = 52, Background = kit.Ground, RequestedThemeVariant = kit.Theme };
            var surface = new Border { Background = kit.Paper, CornerRadius = new CornerRadius(19), ClipToBounds = true, Child = bubble };
            win.Content = surface;
            win.Show();
            try
            {
                await Pump(host,6);
                var editor = Find<ChatTextEditor>(win, "Editor")!;
                check(bubble.IsMinimal && editor.Bounds.Width > 100 && !bubble.Header.IsVisible, $"{theme} empty chat opens as one input row, editor {editor.Bounds}");
                Save(surface, output, "minimal-" + theme,2);
                bubble.FocusEditor();
                win.KeyTextInput("保留我的草稿");
                await Pump(host);
                check(root.Input.ActiveDraft.Text == "保留我的草稿" && native.ViewModel.ChatInputAreaText == editor.Text, "native text input and full chat use the same draft");
                using (editor.BeginComposition())
                {
                    check(bubble.IsComposing, "inline composition stashes no second draft");
                    Find<Button>(win, "Send")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check(!root.Data.HasHistory, "a send click cannot commit an unfinished composition");
                }
                var attachment = new TextSelectionAttachment("The light is fading.");
                root.Input.Draft.AttachmentsSource.Add(attachment);
                bubble.Refresh();
                bubble.Measure(new Size(win.Width, s.BubbleHeight));
                win.Height = Math.Ceiling(bubble.PreferredHeight(s.BubbleHeight));
                await Pump(host);
                check(Find<ChatAttachmentItemsControl>(win, "Attachments")?.ItemsSource?.Cast<object>().Single() == attachment, "borrowed draft attachments stay in the native strip");
                check(Find<Control>(win, "Selection")?.IsVisible == false, "ordinary text selection does not display the repeated element controls");
                var send = Find<Button>(win, "Send")!;
                var bottom = send.TranslatePoint(new Point(0, send.Bounds.Height), win);
                check(bottom is { } p && p.Y <= win.Height - 4, $"{theme} the last composer row fits after adding a selection");
                Save(surface,output,"attached-" + theme,2);
                root.Input.Draft.RemoveAttachment(attachment);
                await root.DispatchAsync(() =>
                {
                    root.Data.StartTurn(new UserChatMessage("怎么简单地解释蓝调时刻？", []));
                    var answer = new AssistantChatMessage();
                    answer.AddSpan(new AssistantChatMessageTextSpan("**蓝调时刻**，指日出前或日落后，天空呈现深蓝色的那一小段时间。\n\n太阳藏在地平线下，街灯已经亮起，天空和灯光的亮度刚好接近。\n\n拍海边的灯塔时，试着把暖光放到画面右侧，留出一片蓝色的海。"));
                    root.Data.Append(answer);
                });
                win.Height = 400;
                bubble.Refresh();
                await Pump(host,12);
                Save(surface,output,"bubble-" + theme,2);
                check(!bubble.IsMinimal && bubble.Header.IsVisible && editor.Text == "保留我的草稿" &&
                    win.GetVisualDescendants().OfType<BufferedMarkdownRenderer>().Any(r => r.DocumentUpdate is not null), "expanded bubble retains unsent text and renders Markdown");
                var picker = Find<ChatCustomAssistantSelector>(win,"Assistant")!;
                picker.SelectedItem = firstAssistant;
                await Wait(host, () => root.Data.Metadata.CustomAssistantId == firstAssistant.Id, "native selector updates this chat");
                check(native.ViewModel.SelectedCustomAssistant == firstAssistant && settings.Model.SelectedCustomAssistant == second,
                    "changing the native assistant selector preserves the next chat's default");
                native.ViewModel.SelectedCustomAssistant = second;
                await Pump(host);
                check(picker.SelectedItem == second, "assistant changes made outside the bubble propagate back");
                Find<Button>(win, "Full")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(action == Intent.Full && native.ViewModel.ChatInputAreaText == "保留我的草稿", "full chat intent retains the draft");
                win.Width = 320;
                await Pump(host);
                Save(surface,output,"narrow-" + theme,2);
                check(editor.Bounds.Width > 150 && Find<Button>(win,"Send")!.TranslatePoint(new Point(24,10),win)?.X < 320, "send affordance remains on screen at minimum width");
                using var capsule = new Capsule(bridge,kit);
                surface.Child = capsule;
                win.Width = s.CapsuleWidth; win.Height = 42;
                await Pump(host);
                check(!capsule.CanPeek && !capsule.SetPeek(true) && Find<TextBlock>(capsule,"CapsuleLabel")?.Text != root.Data.Metadata.Topic,
                    "private conversations do not expose the topic or reply on hover");
                Save(surface,output,"capsule-" + theme,2);
                s.CapsuleWidth = 138;
                win.Width = s.CapsuleWidth;
                capsule.Refresh();
                await Pump(host);
                check(Find<TextBlock>(capsule, "CapsuleLabel")!.TextLayout.TextLines.All(line => !line.HasCollapsed), "a minimum-width status fits the capsule");
                s.CapsuleStyle = CapsuleChoice.Orb;
                win.Width = win.Height = 46;
                capsule.Refresh();
                await Pump(host);
                check(Find<Button>(capsule, "CapsuleHide")?.IsVisible == false && Find<TextBlock>(capsule, "CapsuleLabel")!.Text is null,
                    "the orb hides its title and leaves the entire surface available for dragging");
                surface.Child = null;
            }
            finally { win.Close(); await bubble.Completion; }
        }
    }
}
