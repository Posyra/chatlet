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
using Everywhere.Chat;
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
            await first.DispatchAsync(() => first.Data.Metadata.Rename(Of("沿海堤去灯塔", "A walk to the lighthouse")));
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
            Click(Shell,B("Usage"));
            await Settle(50);
            check(_native.IsVisible && Entry(_native)?.IsEffectivelyVisible == true && Current == first &&
                _native.GetVisualDescendants().OfType<ToggleButton>().Any(t => t.Name == "ContextInsightOpen" && t.IsChecked == true),
                "the full chat screenshot has the original two-turn thread, title action and real Insights drawer");
            Save(_native, Images, "full" + Suffix, 1.5);
            await SelectTextAsync(page);
            await ImageAsync(page);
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

    private async Task SelectTextAsync(Control page)
    {
        await Configure(page,"Theme.Dark", "Swatch.Sky");
        var selected = new TextSelectionAttachment("just as the tide turned");
        _model.Response = Of("这里的 **turned** 指潮水改变了方向。整句可以译作「我们到达码头时，潮水恰好转向」。\n\n只看这句话，无法确定是开始涨潮还是退潮。",
            "It means **the tide changed direction** just as they arrived. It could have started coming in or going out.\n\nThe sentence alone doesn’t say which.");
        var question = new UserChatMessage(Of("这里的 turned 是什么意思？", "Does this mean the tide went out?"), [selected]);
        var accepted = await Chat.SendTextSelectionMessageAsync(question, Chat.Settings.Model.SelectedCustomAssistant);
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
        _model.Response = Of("用 **4∶5 竖版**，从左侧取景。让石墙从左下角伸进画面，把灯塔放在上方三分之一处。\n\n保留前景的小猫，视线就能自然地从草地移到灯塔。",
            "Use a **4:5 portrait crop** on the left. Keep the cat in the foreground and place the lighthouse near the upper third.\n\nLet the curve of the wall connect them.");
        await CompanionChecks.HandoffAsync(host, false, Of("怎么裁成一张竖版明信片？", "How would you crop a portrait postcard?"));
        await Settle(40);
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
