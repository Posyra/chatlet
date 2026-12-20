using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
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
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Record only isolated Avalonia windows. The pointer, captions, wallpaper and travel note are test staging.</summary>
internal sealed class Walkthrough(IModTestContext host, string folder, FileStream output, Action<bool,string> check) : IDisposable
{
    private const int W = 1280, H = 720, Fps = 30;
    private const double Zoom = 1.06;
    private static readonly Vector Dpi = new(96,96);
    private readonly ChatWindow _chat = host.Services.GetRequiredService<ChatWindow>();
    private readonly OfflineModel _client = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
    private readonly RoutingChecks _open = new();
    private readonly RenderTargetBitmap _background = new(new PixelSize(W,H),Dpi);
    private readonly RenderTargetBitmap _screen = new(new PixelSize(W,H),Dpi);
    private readonly byte[] _pixels = GC.AllocateArray<byte>(W*H*4, pinned:true);
    private readonly Geometry _pointer = Geometry.Parse("M0,0 L0,22 L5.8,16.9 L10.2,26 L14.3,23.9 L10.2,15.5 L18,15 Z");
    private readonly Stopwatch _clock = new();
    private Window Bubble => _open.Bubble ?? throw new InvalidOperationException("Missing recording surface");
    private int _frame, _tap = -100, _captionStart;
    private Point _cursor = new(326,494);
    private string _caption = string.Empty;
    private bool _wasClipped;
    private int _speedShots;
    private Button B(string name) => Find<Button>(Bubble,name) ?? throw new InvalidOperationException(name);
    private static readonly IBrush CaptionInk = Kit.Brush("#F6FCFF");

    public static async Task RecordAsync(IModTestContext host, string zip, string folder, Action<bool,string> check)
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        await File.WriteAllTextAsync(Path.Combine(host.GetModDataDirectory(HostChecks.Id), "settings.json"),
            """{"Version":"1.0.0","Motion":1,"Duration":315,"Theme":2,"Palette":1,"Anchor":6,"ManualAnchor":1,"BubbleHeight":406,"EdgeMargin":20}""");
        await CompanionChecks.LoadAsync(host, zip, check, examples: true);
        await using var file = File.Create(Path.Combine(folder, "walkthrough.bgra"));
        using var recorder = new Walkthrough(host, folder, file, check);
        await recorder.Sequence();
    }

    private async Task Sequence()
    {
        using (var bay = new Bitmap("tests/fixtures/bay.png"))
        using (var g = _background.CreateDrawingContext())
        {
            ScenesArt.Wallpaper(g,bay,new Rect(0,0,W,H));
            using (g.PushTransform(Matrix.CreateScale(1.27,1.27)*Matrix.CreateTranslation(16,-4)))
                ScenesArt.Reading(g, bay, new Rect(0,0,906,512));
        }
        var model = _chat.ViewModel;
        if (model.Settings.Model.SelectedCustomAssistant is { } guide) guide.Configuration.ModelId = "Coast Guide";
        var chats = model.ChatContextManager;
        chats.CreateChat(false);
        _chat.Show();
        await Pump(host,6);
        _chat.SizeToContent = SizeToContent.Manual;
        // Show the expanded native workspace. Below the host's threshold an overlay
        // intentionally covers the title actions while the inspector is open.
        _chat.PlatformImpl!.Resize(new Size(1100, 555), WindowResizeReason.User);
        await Pump(host,12);
        var monitor = Desktop.For(_chat.Screens, _chat.Position);
        _chat.Position = new PixelPoint(monitor.Work.Right - 1150, monitor.Work.Bottom - 580);
        _chat.Hide();
        await Pump(host,4);
        _clock.Start();
        Caption(Of("从划词工具栏提问", "Ask from the selection toolbar"));
        await Frames(15);
        await Move(new Point(465,397),25);
        _tap = _frame;
        _client.Response = Of("这里的 **turned** 指潮水换了方向。\n\n这句话可以译作「我们刚到码头，潮水就转向了」。单看这句话，还不知道当时是涨潮还是退潮。",
            "The tide **changed direction** just as they reached the pier.\n\nIt could have started coming in or going out. This sentence doesn’t say which.");
        _client.StreamDelay = IsChinese ? 81 : 44;
        var message = new UserChatMessage(Of("这里的 turned 是什么意思？", "Does this mean the tide went out?"), [new TextSelectionAttachment("just as the tide turned")]);
        var sent = await model.SendTextSelectionMessageAsync(message,model.Settings.Model.SelectedCustomAssistant);
        var chat = chats.Current;
        await chat.DispatchAsync(() => chat.Data.Metadata.Rename(Of("潮汐笔记", "Tide notes")));
        WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        await Frames(26);
        Caption(Of("在原文旁边读回复", "Read the reply beside the passage"));
        await Frames(75);
        check(sent && Bubble.IsVisible && !chat.IsBusy && !_chat.IsVisible && _client.Requests == 1,
            "the recording uses an admitted toolbar question and native streaming response");
        Caption(Of("就地追问", "Ask a follow-up"));
        await Click(Bubble, Find<ChatTextEditor>(Bubble,"Editor")!,18);
        var prompt = Of("能举个涨潮的例子吗？", "How would you say it was coming in?");
        await Type(prompt);
        await Frames(8);
        _client.Response = Of("可以说 **The tide was coming in.**\n\n如果想强调刚开始涨潮，可以说 *The tide had just started to come in.*",
            "Try **The tide was coming in.**\n\nTo emphasize the change, use *The tide had just started to come in.*");
        _client.Hold = true;
        try
        {
            await Click(Bubble,B("Send"),14);
            await Frames(12);
            Caption(Of("收成胶囊，回复继续", "Fold it while the reply continues"));
            // Focus a different real window in the isolated desktop. The click is delivered to
            // the document, and Chatlet must react passively rather than receiving a fold command.
            var paper = new Window { Width = 720, Height = 490, Background = Brushes.White, ShowActivated = false };
            paper.Show();
            var outside = new Point(556, 417);
            await Move(outside, 18, point => Bubble.MouseMove(ToLocal(Bubble, point)));
            paper.Activate();
            paper.MouseMove(outside);
            paper.MouseDown(outside, MouseButton.Left);
            _tap = _frame;
            await Frames(2);
            paper.MouseUp(outside, MouseButton.Left);
            await Frames(26);
            paper.Close();
            if (Find<Control>(Bubble,"CapsuleGrip") is not { IsEffectivelyVisible: true })
                throw new InvalidOperationException($"An outside press did not fold the visible bubble in time (frame {_frame}, size {Bubble.ClientSize}, time {_clock.Elapsed}).");
            check(chat.IsBusy && _client.Requests == 2 && Find<Control>(Bubble,"Capsule") is not null, "the pending second request continues in the capsule");
            Caption(Of("拖到顺手的位置", "Drag it into place"));
            await Drag();
            await Frames(10);
        }
        finally { _client.Hold = false; }
        await Frames(84);
        check(!chat.IsBusy && chat.Data.SelectedTurns.Count == 2 && Find<TextBlock>(Bubble,"CapsuleLabel")?.Text == Of("回复就绪", "Ready"),
            "the recording captured a real reply-ready state");
        Caption(Of("点一下，回到刚才的回答", "Click to read the new answer"));
        await Click(Bubble, Find<Control>(Bubble,"CapsuleGrip")!,16);
        await Frames(60);
        await Click(Bubble,Find<ChatTextEditor>(Bubble,"Editor")!,14);
        var draft = Of("换一种更口语的说法呢？", "How about a more casual version?");
        await Type(draft);
        Caption(Of("点开用量环，就地查看上下文", "Inspect context from the composer ring"));
        await Click(Bubble, B("Meter"), 23);
        await Frames(62);
        check(Bubble.IsVisible && !_chat.IsVisible && Find<Control>(Bubble, "Insights")?.IsEffectivelyVisible == true,
            "the composer meter shows the real inspector inside the bubble");
        Caption(Of("带着草稿切回完整聊天", "Take your draft into full chat"));
        await Click(Bubble, B("Insights.Full"), 27);
        await Frames(66);
        check(_chat.IsVisible && !Bubble.IsVisible && _chat.GetVisualDescendants().OfType<ToggleButton>().Any(t => t.Name == "ContextInsightOpen" && t.IsChecked == true) &&
            model.ChatInputAreaText == draft, "the handoff reveals the real Context Insight drawer and retains the draft");
        Caption(Of("同一段对话，随时变回气泡", "Same conversation, back in the bubble"));
        var entry = RoutingChecks.Entry(_chat)!;
        check(_chat.Morphology == ChatWindowMorphology.Expanded && entry.IsEffectivelyVisible && entry.Bounds.Width > 0,
            "the expanded title action stays visible beside the active inspector");
        await Click(_chat, entry, 25);
        await Frames(39);
        check(Bubble.IsVisible && !_chat.IsVisible && chats.Current == chat && Find<ChatTextEditor>(Bubble,"Editor")?.Text == draft && _client.Requests == 2,
            "returning from the full host window preserves both the thread and unsent draft");
        await Move(new Point(525, 468),20);
        await Frames(17);
        check(!_wasClipped && _speedShots > 4, $"all active surfaces fit the camera throughout {_frame} frames, including {_speedShots} animated frames");
        Console.WriteLine($"Video {_frame} frames · {_frame/(double)Fps:F2} s");
    }

    private async Task Type(string text)
    {
        foreach (var letter in text)
        {
            Bubble.KeyTextInput(letter.ToString());
            await Frames(IsChinese ? 3 : 1);
        }
    }

    private void Caption(string text)
    {
        _caption = text;
        _captionStart = _frame;
    }

    private async Task Move(Point target, int count, Action<Point>? moved = null)
    {
        var from = _cursor;
        for (var i=1; i<=count; i++)
        {
            var t = i/(double)count;
            _cursor = from + (target-from)*(t*t*(3-2*t));
            moved?.Invoke(_cursor);
            await Frames(1);
        }
    }

    private async Task Click(Window w, Control target, int frames)
    {
        var location = target.TranslatePoint(new Rect(target.Bounds.Size).Center,w)!.Value;
        await Move(ToStage(w,location),frames, point => w.MouseMove(ToLocal(w,point)));
        w.MouseMove(location);
        w.MouseDown(location,MouseButton.Left);
        _tap = _frame;
        await Frames(3);
        w.MouseUp(location,MouseButton.Left);
        await Frames(4);
    }

    private async Task Drag()
    {
        var grip = Find<Control>(Bubble,"CapsuleGrip")!;
        var p = grip.TranslatePoint(new Point(55,15),Bubble)!.Value;
        await Move(ToStage(Bubble,p),16,point => Bubble.MouseMove(ToLocal(Bubble,point)));
        Bubble.MouseDown(p,MouseButton.Left);
        _tap = _frame;
        await Frames(4);
        var start = Bubble.Position;
        // Stage the actual grip in the lower portion of the recording. A capsule dragged
        // near the bottom grows upward from its new home, independently of the old bubble.
        await Move(new Point(916, 554), 32, point => Bubble.MouseMove(ToLocal(Bubble,point),RawInputModifiers.LeftMouseButton));
        Bubble.MouseUp(ToLocal(Bubble,_cursor), MouseButton.Left);
        check(Bubble.Position.Y > start.Y + 180 && Math.Abs(ToStage(Bubble, p).Y - 554) < 8,
            "the capsule followed the pointer to its new home on the actual grip");
    }

    private Rect Frame(Window w)
    {
        var size = w.ClientSize;
        var area = Desktop.For(w.Screens, w.Position).Work;
        return new Rect(Math.Round(1260 + (w.Position.X - area.Right)*Zoom), Math.Round(647 + (w.Position.Y - area.Bottom)*Zoom),
            Math.Ceiling(size.Width*Zoom),Math.Ceiling(size.Height*Zoom));
    }

    private Point ToStage(Window w, Point value) => Frame(w).Position + value*Zoom;
    private Point ToLocal(Window w, Point value) => (value-Frame(w).Position)/Zoom;

    private async Task Frames(int count)
    {
        for (var i=0;i<count;i++)
        {
            var target = _frame * 1000d/Fps;
            var wait = target - _clock.Elapsed.TotalMilliseconds;
            if (wait > 0) await Task.Delay(TimeSpan.FromMilliseconds(wait));
            await host.DrainUIAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using (var g = _screen.CreateDrawingContext())
            {
                g.DrawImage(_background,new Rect(0,0,W,H));
                if (_chat.IsVisible) WindowImage(_chat,g);
                if (_open.Bubble is { IsVisible: true } shell) WindowImage(shell,g);
                Decorations(g);
            }
            if (_frame % 60 == 0) _screen.Save(Path.Combine(folder,$"clip-{_frame:D3}.png"), PngBitmapEncoderOptions.Default);
            _screen.CopyPixels(new PixelRect(0,0,W,H), Marshal.UnsafeAddrOfPinnedArrayElement(_pixels,0), _pixels.Length, W*4);
            if (_screen.Format == PixelFormat.Rgba8888)
                for (var j=0; j<_pixels.Length; j+=4) (_pixels[j],_pixels[j+2]) = (_pixels[j+2],_pixels[j]);
            output.Write(_pixels);
            _frame++;
        }
    }

    private void WindowImage(Window w, DrawingContext g)
    {
        if (w.Opacity < .01) return;
        var native = w == _chat;
        var control = native ? w : (Control)w.Content!;
        var rect = Frame(w);
        if (rect.X < -3 || rect.Right > W+3 || rect.Y < -3 || rect.Bottom > H+3)
        {
            if (!_wasClipped) Console.WriteLine($"Outside viewport at {_frame}, {w.Name} {w.Position} {rect}");
            _wasClipped = true;
        }
        var zoom = Zoom;
        using var shot = new RenderTargetBitmap(PixelSize.FromSize(control.Bounds.Size, zoom), new Vector(96*zoom,96*zoom));
        shot.Render(control);
        if (native)
        {
            using (g.PushOpacity(w.Opacity))
            {
                for (var i=10;i>0;i--)
                    g.DrawRectangle(Kit.Brush("#07112135"),null,new Rect(rect.X-i,rect.Y-i+2,rect.Width+2*i,rect.Height+2*i),14+i,14+i);
            }
            // RenderTargetBitmap.Size is in DIPs, but the source crop is in backing pixels.
            using (g.PushClip(new RoundedRect(rect,14)))
                g.DrawImage(shot, new Rect(0, 0, shot.PixelSize.Width, shot.PixelSize.Height), rect);
        }
        else
        {
            if (control.GetVisualDescendants().Any(c => c is Panel && c.Opacity is > 0 and < .999)) _speedShots++;
            g.DrawImage(shot, new Rect(0,0,shot.PixelSize.Width,shot.PixelSize.Height),rect);
        }
    }

    private void Decorations(DrawingContext g)
    {
        var t = Math.Min((_frame - _captionStart + 1)/8d,1);
        var line = new FormattedText(_caption,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default,FontStyle.Normal,FontWeight.SemiBold),18,CaptionInk);
        var y = 675 + 7*(1-t)*(1-t);
        var lineWidth = Math.Ceiling(line.Width);
        using (g.PushOpacity(t))
        {
            g.DrawRectangle(Kit.Brush("#ED122D39"),null,new Rect((W-lineWidth)/2-21,y-22,lineWidth+42,44),22,22);
            g.DrawText(line,new Point(Math.Round((W-lineWidth)/2),Math.Round(y-line.Height/2)));
        }
        var age = (_frame-_tap)/14d;
        if (age is >= 0 and < 1)
        {
            var radius = 8+20*age;
            using (g.PushOpacity(1-age))
                g.DrawEllipse(Kit.Brush("#5515C9B3"), new Pen(Kit.Brush("#D5FFFC"),2), _cursor,radius,radius);
        }
        using (g.PushTransform(Matrix.CreateTranslation(_cursor.X,_cursor.Y)))
        {
            g.DrawGeometry(Kit.Brush("#172A3C"),new Pen(Brushes.White,2.15, lineJoin: PenLineJoin.Round),_pointer);
        }
    }

    public void Dispose()
    {
        _client.Hold = false;
        _open.Dispose();
        _screen.Dispose();
        _background.Dispose();
    }
}
