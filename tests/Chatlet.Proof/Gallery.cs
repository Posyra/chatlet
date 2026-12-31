using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Chat.Plugins;
using Everywhere.AI;
using Everywhere.Harness;
using Everywhere.Messages;
using Everywhere.Modding.Testing;
using Everywhere.ViewModels;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Proof.RoutingChecks;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Capture the installed ZIP and its real actions. Only the travel note, wallpaper and responses are fixtures.</summary>
internal sealed class Gallery(IModTestContext host, string output, Action<bool,string> check) : IDisposable
{
    private readonly RoutingChecks _opened = new();
    private readonly Bitmap _bay = new("tests/fixtures/bay.png");
    private readonly ChatWindow _native = host.Services.GetRequiredService<ChatWindow>();
    private readonly OfflineModel _model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
    private ChatWindowViewModel Chat => _native.ViewModel;
    private RootChatContext Current => Chat.ChatContextManager.Current;
    private Window Shell => _opened.Bubble ?? throw new InvalidOperationException("The bubble did not open.");
    private string Suffix => IsChinese ? ".zh-Hans" : "";
    private const string Images = "docs/images";
    private const string Extras = "docs/examples";
    private Button B(string name) => Find<Button>(Shell,name) ?? throw new InvalidOperationException("Missing bubble control " + name);
    private ChatTextEditor Editor => Find<ChatTextEditor>(Shell,"Editor")!;
    private async Task Settle(int frames = 26) => await Pump(host,frames);

    public static async Task RunAsync(IModTestContext host, string zip, string output, Action<bool,string> check)
    {
        Directory.CreateDirectory(Images);
        Directory.CreateDirectory(Extras);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        await CompanionChecks.LoadAsync(host, zip, check, examples: true);
        using var gallery = new Gallery(host,output,check);
        await gallery.Sequence();
    }

    private async Task Sequence()
    {
        var page = (Control)host.Services.GetRequiredService<MainViewModel>().Items.Single(i => i.Tag as string == HostChecks.Id).Route!;
        var hub = new Window { Width = 998, Height = 778, WindowDecorations = WindowDecorations.None, Content = page };
        hub.Show();
        try
        {
            await Settle();
            check(Find<Button>(page,"Framelet")?.IsEffectivelyEnabled == true && Find<Button>(page,"Insights")?.IsEffectivelyEnabled == true,
                "the workbench screenshot reflects the two installed companions");
            Save(page, Images, "home" + Suffix, 1.5);
            var guide = Chat.SelectedCustomAssistant!;
            guide.Configuration.ModelId = "Coast Guide";
            guide.Configuration.Schema = ModelProviderSchema.OpenAIResponses;
            guide.OpenAIResponsesOptions.ReasoningEffort = "low|medium|high";
            guide.OpenAIResponsesOptions.SelectedReasoningEffort = "high";
            var first = Chat.ChatContextManager.CreateChat(false);
            _native.Show();
            await Settle(5);
            _native.SizeToContent = SizeToContent.Manual;
            _native.PlatformImpl!.Resize(new Size(1100, 686), WindowResizeReason.User);
            await Settle(18);
            Click(_native, Entry(_native)!);
            await Settle();
            await Type(Of("傍晚想去灯塔散步", "A sunset walk to the lighthouse"));
            Capture("quick", 584, 205, 2, extra: true);
            _model.Response = Of("走**海堤小路**吧。从旧码头出发，沿着白石墙往西走，过了雏菊花田就能看见灯塔。\n\n日落前半小时到塔下，刚好能看到金色的光铺满海面。",
                "Take the **sea wall path**. Start at the old pier and follow the white stone wall west, past the daisies.\n\nAim to arrive half an hour before sunset, when the whole bay turns gold.");
            await Type(Of("从旧码头去灯塔，哪条路风景好？", "What’s the scenic route from the pier?"));
            await Send();
            await first.DispatchAsync(() => first.Data.Metadata.Rename(Of("沿海堤去灯塔", "Coastal walk")));
            await Type(Of("路上有适合拍照的地方吗？", "Where should I stop for a photo?"));
            await Settle(17);
            Capture("bubble", 840, 470, 1.5);
            _model.Response = Of("在**石墙的第一个弯道**停一下。把雏菊留在画面左下角，等一艘白帆经过灯塔旁边再按快门。",
                "Stop at the **first bend in the wall**. Frame the daisies in the lower left, then wait for a white sail to pass the lighthouse.");
            _model.Hold = true;
            try
            {
                await Send(hold: true);
                Shell.MouseMove(new Point(2, 2));
                Shell.MouseDown(new Point(2, 2), MouseButton.Left);
                Shell.MouseUp(new Point(2, 2), MouseButton.Left);
                await Settle();
                check(Find<Control>(Shell,"Capsule")?.IsVisible == true && Current.IsBusy, "the capsule captures the ongoing second answer");
                CheckCapsule();
                Capture("responding", 495, 194, 2, extra: true);
            }
            finally { _model.Hold = false; }
            await Wait(host, () => !Current.IsBusy, "second answer", 16000);
            await Settle();
            check(Find<TextBlock>(Shell,"CapsuleLabel")?.Text == Of("回复就绪", "Ready"), "the real completion cue is visible");
            CheckCapsule();
            Capture("capsule", 495, 278, 2);
            Click(Shell,Find<Control>(Shell,"CapsuleGrip")!);
            await Settle(35);
            await Type(Of("要带三脚架吗？", "Should I pack a tripod?"));
            await Settle(26);
            Click(Shell,B("Meter"));
            await Settle(48);
            check(!_native.IsVisible && Find<Control>(Shell, "Insights")?.IsEffectivelyVisible == true, "the live bubble hosts Context Insight");
            Capture("insights", 738, 566, 1.5, extra: true);
            Click(Shell, B("Insights.Full"));
            await Settle(50);
            check(_native.IsVisible && Entry(_native)?.IsEffectivelyVisible == true && Current == first &&
                _native.GetVisualDescendants().OfType<ToggleButton>().Any(t => t.Name == "ContextInsightOpen" && t.IsChecked == true),
                "the full chat screenshot has the original two-turn thread, title action and real Insights drawer");
            // The headless mouse can remain on the title-bar action after the
            // preceding switch. Park it over empty space so no hover tip covers chat.
            _native.MouseMove(new Point(_native.ClientSize.Width * .5, 12));
            await Settle(20);
            Save(_native, Images, "full" + Suffix, 1.5);
            await SidebarAsync();
            await SelectTextAsync(page);
            await ImageAsync(page);
            await MoreExamplesAsync();
            await SteeringAsync();
        }
        finally
        {
            hub.Content = null;
            hub.Close();
            if (_opened.Bubble is { IsVisible: true } window)
                KeyPress(window, Key.W, OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control);
            await Settle(16);
        }
    }

    private async Task SidebarAsync()
    {
        var chat = Current;
        var draft = chat.Input.Draft.Text;
        var sidebar = _native.RightSidebar;
        var inspector = sidebar.ActiveTabId;
        Click(_native, _native.FindControl<Button>("RightSidebarNewTabButton")!);
        await Settle(21);
        var tile = _native.FindControl<Border>("RightSidebarContentHost")!.GetVisualDescendants().OfType<Button>()
            .Single(b => b.DataContext is ChatRightSidebarTemplate { Id: ChatExtensions.SidebarId } && b.Classes.Contains("Launcher"));
        tile.BringIntoView();
        await Settle(10);
        Click(_native, tile);
        await Wait(host, () => sidebar.ActiveTabId == ChatExtensions.SidebarId, "the native Chatlet controls");
        _native.MouseMove(new Point(_native.ClientSize.Width * .5, 12));
        await Settle(25);
        check(_native.IsVisible && Current == chat && chat.Input.Draft.Text == draft &&
            Find<Button>(_native, "Launch.Expand")?.IsEffectivelyVisible == true, "opening controls keeps the draft in full chat");
        Save(_native, Extras, "sidebar" + Suffix, 1.5);
        sidebar.CloseTab(ChatExtensions.SidebarId);
        await Settle(20);
        check(sidebar.ActiveTabId == inspector, "closing the controls returns to the original inspector");
    }

    private async Task SteeringAsync()
    {
        var chat = Chat.ChatContextManager.CreateChat(false);
        await chat.DispatchAsync(() =>
        {
            chat.Data.Metadata.Rename(Of("灯塔潮汐", "Tides at the lighthouse"));
            chat.Data.StartTurn(new UserChatMessage(Of("明天几点可以走海堤？", "When can I walk the seawall tomorrow?"), []));
            var turn = chat.Data.Append(new AssistantChatMessage { IsBusy = true });
            var tide = SubagentChecks.AddChild(chat, turn, Of("潮汐预报", "Tide forecast"));
            SubagentChecks.AddCall(turn, tide, Of("查一下低潮时间。", "Check low tide."), Of("傍晚六点是低潮。", "Low tide is at six."));
        });
        await Settle(24);
        foreach (var group in chat.Presentation.Rows.OfType<ActivityGroupPresentationRow>().ToArray()) group.IsExpanded = true;
        var item = chat.PendingInputs.Enqueue(new UserChatMessage(Of("请按日落时间倒推。", "Work back from sunset, please."), []),
            ChatInputDeliveryMode.Queue, Chat.SelectedCustomAssistant);
        await Settle(24);
        Click(Shell, B("Tray"));
        await Settle(12);
        Click(Shell, B("Queue.Steer"));
        await Settle(26);
        Shell.MouseMove(new Point(4, 4));
        await Settle(10);
        check(item.IsSteer && B("Steer.Queue").IsEffectivelyVisible && Shell.GetVisualDescendants().OfType<Button>()
            .Any(b => b.CommandParameter is ChatMetadata && b.IsEffectivelyVisible), "the inline correction follows an accessible child conversation");
        Capture("steering", 738, 568, 1.5, extra: true);
    }

    private async Task UsageAsync()
    {
        var usage = new ChatUsageDetails();
        usage.Update(new Microsoft.Extensions.AI.ChatResponse(new Microsoft.Extensions.AI.ChatMessage(Microsoft.Extensions.AI.ChatRole.Assistant, "ok"))
            { Usage = new Microsoft.Extensions.AI.UsageDetails { InputTokenCount = 18_250, CachedInputTokenCount = 11_600, OutputTokenCount = 310, TotalTokenCount = 18_560 } });
        await Current.ReportContextUsageAsync(usage, "Coast Guide", 64_000);
        await Settle(30);
    }

    private async Task MoreExamplesAsync()
    {
        var current = Chat.ChatContextManager.CreateChat(false);
        await current.DispatchAsync(() =>
        {
            current.Data.Metadata.Rename(Of("灯塔漫步", "Walk to the lighthouse"));
            current.Data.StartTurn(new UserChatMessage(Of("日落前走到灯塔，怎么安排？", "How do I reach the lighthouse by sunset?"), []));
            current.Data.Append(ActivityChecks.Example(false));
        });
        await UsageAsync();
        await Settle(20);
        var projection = current.Presentation;
        var summary = projection.Rows.OfType<ProcessSummaryPresentationRow>().First();
        summary.IsExpanded = true;
        await Settle(23);
        foreach (var group in projection.Rows.OfType<ActivityGroupPresentationRow>())
        {
            group.IsExpanded = true;
            foreach (var item in group.Items) item.IsExpanded = true;
        }
        foreach (var item in projection.Rows.OfType<ActivityItemPresentationRow>()) item.IsExpanded = true;
        await Settle(42);
        check(Shell.GetVisualDescendants().OfType<ChatPluginDisplayBlockPresenter>().Any(x => x.IsEffectivelyVisible),
            "the illustrated route is a real tool display block");
        Capture("activity", 738, 568, 1.5, extra: true);
        summary.IsExpanded = false;
        await Settle(24);
        using var cancel = new CancellationTokenSource();
        var question = current.UserInterfaceBroker.HandleAskQuestionAsync([new ChatPluginQuestion
        {
            Id = "view", Question = Of("想在哪儿停下来拍照？", "Where would you like to stop for a picture?"),
            Options = [new() { Content = Of("海堤弯道", "Sea wall"), Description = Of("能看见海湾和灯塔", "Views of the bay and lighthouse") },
                new() { Content = Of("雏菊花田", "Daisy field"), Description = Of("绕行约 5 分钟", "A five-minute detour") }]
        }], cancel.Token);
        await Settle(40);
        var card = Shell.GetVisualDescendants().OfType<AskQuestionCard>().Single(x => x.IsEffectivelyVisible);
        card.CurrentQuestion!.OptionWrappers[0].IsSelected = true;
        card.CurrentQuestion.FreeformText = Of("想拍到夕阳下的白帆。", "I’d like to catch a sailboat at sunset.");
        await Settle(22);
        check(!question.IsCompleted, "the example form displays an unsubmitted answer");
        Capture("question", 738, 568, 1.5, extra: true);
        cancel.Cancel();
        try { await question; } catch (OperationCanceledException) { }
        await Settle(26);
        current.Input.Draft.AttachmentsSource.Add(new TextSelectionAttachment("The tide turned as we reached the pier."));
        await Settle(26);
        await MenuAsync("Prompts", "quick-actions");
        await MenuAsync("More", "options");
    }

    private async Task MenuAsync(string action, string name)
    {
        Window? menu = null;
        using var listener = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Name == "ChatletMenu") menu = window;
        }, RoutingStrategies.Direct, true);
        Click(Shell, B(action));
        await Settle(20);
        if (menu is not { Content: Control panel, IsVisible: true }) throw new InvalidOperationException("Missing " + name);
        const double dpi = 1.5;
        var main = (Control)Shell.Content!;
        var width = 845; var height = 570;
        using var image = new RenderTargetBitmap(new PixelSize((int)Math.Round(width * dpi), (int)Math.Round(height * dpi)), new Vector(96, 96));
        using (var g = image.CreateDrawingContext())
        using (g.PushTransform(Matrix.CreateScale(dpi, dpi)))
        {
            ScenesArt.Wallpaper(g, _bay, new Rect(0, 0, width, height));
            void Draw(Control control, double center)
            {
                using var shot = new RenderTargetBitmap(PixelSize.FromSize(control.Bounds.Size, dpi), new Vector(96 * dpi, 96 * dpi));
                shot.Render(control);
                var w = shot.PixelSize.Width / dpi; var h = shot.PixelSize.Height / dpi;
                g.DrawImage(shot, new Rect(0, 0, shot.PixelSize.Width, shot.PixelSize.Height),
                    new Rect(Math.Round((center - w * .5) * dpi) / dpi, Math.Round((height - h) * dpi * .5) / dpi, w, h));
            }
            Draw(main, 258); Draw(panel, 660);
        }
        check(panel.Bounds.Height <= height && panel.Bounds.Width <= 335 && main.Bounds.Height <= height,
            "both live surfaces fit the " + name + " comparison");
        image.Save(Path.Combine(Extras, name + Suffix + ".png"), PngBitmapEncoderOptions.Default);
        KeyPress(Shell, Key.Escape);
        await Settle(12);
    }

    private async Task SelectTextAsync(Control page)
    {
        await Configure(page,"Theme.Dark", "Swatch.Sky");
        var selected = new TextSelectionAttachment("just as the tide turned");
        _model.Response = Of("这里的 **turned** 指潮水改变了方向。整句可以译作「我们到达码头时，潮水恰好转向」。\n\n只看这句话，无法确定是开始涨潮还是退潮。",
            "It means **the tide changed direction** just as they arrived. It could have started coming in or going out.\n\nThe sentence alone doesn’t say which.");
        var question = new UserChatMessage(Of("这里的 turned 是什么意思？", "Does this mean the tide went out?"), [selected]);
        var accepted = await Chat.SendTextSelectionMessageAsync(question, Chat.SelectedCustomAssistant);
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Wait(host, () => !Current.IsBusy && Shell.IsVisible, "selection reply", 16000);
        await Current.DispatchAsync(() => Current.Data.Metadata.Rename(Of("读懂这句英文", "Reading by the sea")));
        await Settle();
        await Type(FollowUp.From(new ChatletSettings())[1].Text);
        check(accepted && _model.Requests == 3 && !Current.IsBusy && Current.Input.HasContent, "the selection reply leaves the follow-up in the live, unsent draft");
        Capture("selection", 906, 512, 1.5, note: true);
    }

    private async Task ImageAsync(Control page)
    {
        await Configure(page, "Swatch.Iris");
        _model.Reasoning = Of("对照石墙和灯塔的位置，检查竖版取景。", "Checking vertical framing against the wall and the lighthouse.");
        _model.Response = Of("用 **4∶5 竖版**，从左侧取景。让石墙从左下角伸进画面，把灯塔放在上方三分之一处。\n\n保留前景的小猫，视线就能自然地从草地移到灯塔。",
            "Use a **4:5 portrait crop** on the left. Keep the cat in the foreground and place the lighthouse near the upper third.\n\nLet the curve of the wall connect them.");
        await CompanionChecks.HandoffAsync(host, false, Of("怎么裁成一张竖版明信片？", "How would you crop a portrait postcard?"));
        await Settle(40);
        _model.Reasoning = null;
        await Current.DispatchAsync(() => Current.Data.Metadata.Rename(Of("灯塔明信片", "Lighthouse postcard")));
        await Type(Of("上方要留多少天空？", "How much sky should I leave?"));
        check(Shell.IsVisible && !_native.IsVisible && _model.Requests == 4 && Current.Data.SelectedTurns.Count == 1 &&
            TurnContent.Read(Current.Data.SelectedTurns[^1]).Attachments.FirstOrDefault() is FileAttachment { Image: not null },
            "the vision screenshot shows Framelet’s real image preview and answer");
        Capture("vision", 848, 524, 1.5);
    }

    private void CheckCapsule()
    {
        var label = Find<TextBlock>(Shell,"CapsuleLabel")!;
        check(!label.TextLayout.TextLines.Any(line => line.HasCollapsed), "the capsule status is readable without ellipsis");
    }

    private async Task Configure(Control page, params string[] items)
    {
        foreach (var item in items)
        {
            var control = Find<Button>(page,item)!;
            control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle(7);
        }
    }

    private async Task Send(bool hold = false)
    {
        var count = _model.Requests;
        Click(Shell,B("Send"));
        await Wait(host, () => _model.Requests > count && (hold || !Current.IsBusy), "native response", 18000);
        await Settle(hold ? 5 : 27);
    }

    private async Task Type(string text)
    {
        Editor.Text = text;
        await Settle(8);
        if (Editor.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().FirstOrDefault() is { } box)
            box.CaretOffset = box.Document.TextLength;
        var center = new Point(Shell.ClientSize.Width-5, Shell.ClientSize.Height-6);
        Shell.MouseMove(center);
        if (Current.Input.ActiveDraft.Text != text) throw new InvalidOperationException("Draft mismatch");
    }

    private void Capture(string name, int width, int height, double dpi, bool extra = false, bool note = false)
    {
        if (!Shell.IsVisible || _native.IsVisible) throw new InvalidOperationException("Expected the actual bubble to be the active surface.");
        var target = (Control)Shell.Content!;
        var size = target.Bounds.Size;
        var scale = new Vector(96*dpi, 96*dpi);
        using var window = new RenderTargetBitmap(PixelSize.FromSize(size,dpi), scale);
        window.Render(target);
        var offset = name switch { "quick" => (width - size.Width) * .5, "capsule" or "responding" => width - size.Width - 37, _ => width - size.Width - 26 };
        using var desktop = new RenderTargetBitmap(new PixelSize((int)Math.Round(width*dpi), (int)Math.Round(height*dpi)), new Vector(96,96));
        using (var g = desktop.CreateDrawingContext())
        using (g.PushTransform(Matrix.CreateScale(dpi,dpi)))
        {
            var viewport = new Rect(0,0,width,height);
            ScenesArt.Wallpaper(g, _bay, viewport);
            if (note) ScenesArt.Reading(g, _bay, new Rect(0,0,width,height));
            // Avalonia's render target carries logical DPI while the drawing API addresses source pixels.
            g.DrawImage(window, new Rect(0, 0, window.PixelSize.Width, window.PixelSize.Height),
                new Rect(Math.Round(offset*dpi)/dpi, Math.Round((height-size.Height)*dpi/2)/dpi, window.PixelSize.Width/dpi, window.PixelSize.Height/dpi));
        }
        check(size.Width <= width && size.Height <= height, $"{name}{Suffix} fits without clipping ({size})");
        desktop.Save(Path.Combine(extra ? Extras : Images, name + Suffix + ".png"), PngBitmapEncoderOptions.Default);
        if (name == "vision") Save(target,output,"vision-control" + Suffix,2);
    }

    public void Dispose() { _opened.Dispose(); _bay.Dispose(); }
}
