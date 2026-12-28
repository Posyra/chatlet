using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Media.Imaging;
using System.Runtime.InteropServices;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Harness;
using Everywhere.Modding.Testing;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Proof.Tools;

namespace Posyra.Chatlet.Proof;

/// <summary>Observe both live surfaces throughout the swap, not just their final visibility.</summary>
internal static class HandoffChecks
{
    private static double Background(RenderTargetBitmap source)
    {
        var size = source.PixelSize;
        var pixel = GC.AllocateArray<byte>(32 * 32 * 4, pinned: true);
        source.CopyPixels(new PixelRect(42, size.Height / 2, 32, 32), Marshal.UnsafeAddrOfPinnedArrayElement(pixel, 0), pixel.Length, 128);
        var sum = 0L;
        for (var i = 0; i < pixel.Length; i += 4) sum += pixel[i] + pixel[i + 1] + pixel[i + 2];
        return sum / (32 * 32 * 3d);
    }

    public static async Task RunAsync(IModTestContext host, string output, Action<bool, string> check)
    {
        var native = host.Services.GetRequiredService<ChatWindow>();
        var model = (OfflineModel)host.Services.GetRequiredService<IModelSessionFactory>();
        var before = model.Requests;
        var settings = new ChatletSettings
        {
            Motion = MotionChoice.Full, Duration = 240, ManualAnchor = AnchorChoice.Last,
            BubbleWidth = 406, BubbleHeight = 312, IsAutoHeight = false
        };
        native.Hide();
        native.Width = 690;
        native.Height = 540;
        native.SizeToContent = SizeToContent.Manual;
        native.Position = new PixelPoint(312, 125);
        using var windows = new RoutingChecks();
        using var session = new ChatSession(host.Services, settings, _ => false,
            host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Chatlet.Handoff"));
        session.Start();
        var bridge = session.Bridge;
        var chat = bridge.Manager.CreateChat(false);
        var selection = new TextSelectionAttachment("Sample paragraph");
        chat.Input.Draft.AttachmentsSource.Add(selection);
        chat.Input.Draft.Text = "A draft kept across all three surfaces";
        bridge.Run(Intent.Fold);
        var shell = (FloatingChat)windows.Bubble!;
        await Wait(host, () => shell.IsOpen && Find<Control>(shell, "Capsule")?.Opacity == 1, "a visible capsule");
        await Pump(host, 19);
        var capsulePosition = shell.Position;
        bridge.Run(Intent.Expand);
        await Wait(host, () => Find<Control>(shell, "Capsule") is null, "an expanded capsule");
        var sheetPosition = shell.Position;
        var hiddenFirst = false;
        var maskedOnOpen = false;
        var overlap = false;
        void ObserveHost(object? _, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.IsVisibleProperty && native.IsVisible) maskedOnOpen = native.Opacity == 0;
            if (e.Property == Visual.OpacityProperty && native.Opacity > .99 && native.IsVisible && shell.IsVisible &&
                Find<Control>(shell, "Transition.Full") is { Opacity: >= .99 }) overlap = true;
        }
        void ObserveShell(object? _, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.IsVisibleProperty && !shell.IsVisible && (!native.IsVisible || native.Opacity < .99)) hiddenFirst = true;
        }
        native.PropertyChanged += ObserveHost;
        shell.PropertyChanged += ObserveShell;
        try
        {
            var starter = native.FindControl<Control>("ChatEmptyStateView");
            var reduced = MotionPreference.ReducedProperty;
            var beforeMotion = starter is not null && reduced is not null && starter.GetValue(reduced);
            bridge.Run(Intent.Full);
            if (starter is not null && reduced is not null)
                check(starter.GetValue(reduced), "only the covered starter view settles immediately during the shared zoom");
            var image = Find<FullPreview.PreviewSurface>(shell, "Transition.Full");
            check(maskedOnOpen && native.IsVisible && native.Opacity == 0 && shell.IsVisible && image is { Source: null },
                "cover the real chat before Show and start zoom without capturing the transient drawer overlay");
            await Wait(host, () => image?.Source is not null, "a settled full-window capture during the zoom");
            var sample = Background(image!.Source!);
            image.Source!.Save(Path.Combine(output, "handoff-source.png"), PngBitmapEncoderOptions.Default);
            await Wait(host, () => !shell.IsVisible && native.Opacity == 1, "the native frame to replace the outgoing surface");
            using (var after = FullPreview.Capture(native, MotionChoice.Full))
            {
                var final = Background(after!.Visual.Source!);
                check(Math.Abs(final - sample) < 8 && final > 0,
                    $"the covered and live templates have the same background luminance ({sample:F1} and {final:F1})");
                after.Visual.Source!.Save(Path.Combine(output, "handoff-after.png"), PngBitmapEncoderOptions.Default);
            }
            if (starter is not null && reduced is not null)
                check(starter.GetValue(reduced) == beforeMotion, "revealing the chat restores the original starter motion preference");
            check(!hiddenFirst && overlap && image?.Source is null,
                "the real chat is visible under the seated preview before it retires, without a gap or retained snapshot");
            bridge.Run(Intent.Expand);
            check(shell.IsVisible && native.IsVisible && Find<Control>(shell, "Transition.Full") is not null,
                "the native source remains behind the first rendered compact frame");
            await Wait(host, () => !native.IsVisible && shell.IsOpen && Find<Control>(shell, "Transition.Full") is null, "complete reverse zoom");
            check(shell.Position == sheetPosition, "a full chat round trip preserves the bubble origin");
            bridge.Run(Intent.AutoFold);
            await Wait(host, () => Find<ChatTextEditor>(shell, "Editor") is null, "fold after a full chat visit");
            check(shell.Position == capsulePosition, "a full chat visit cannot change the capsule return point");
            bridge.Run(Intent.Expand);
            await Pump(host, 3);
            bridge.Run(Intent.Full);
            await Pump(host, 2);
            bridge.Run(Intent.Expand);
            await Wait(host, () => shell.IsOpen && !native.IsVisible && Find<Control>(shell, "Transition.Full") is null,
                "return to the interrupted sheet");
            check(Find<ChatTextEditor>(shell, "Editor")?.Text == chat.Input.Draft.Text && bridge.Current == chat &&
                chat.Input.Draft.Attachments.Single() == selection && model.Requests == before,
                "overlapping fold and host reversals keep the same unsent text, selection and conversation");
            bridge.Run(Intent.Full);
            await Wait(host, () => native.IsVisible && native.Opacity == 1, "host cover to lift");
            bridge.Run(Intent.Full);
            await Pump(host, 18);
            check(!shell.IsVisible && native.IsVisible && native.Opacity == 1, "repeating Full during the last frame cannot strand an overlay");
            bridge.Run(Intent.Expand);
            await Wait(host, () => shell.IsOpen && !native.IsVisible && Find<Control>(shell, "Transition.Full") is null, "finish compact swap");
            bridge.Run(Intent.Full);
            bridge.Run(Intent.Hide);
            await Wait(host, () => !shell.IsVisible, "hide while the host is covered");
            await Pump(host, 4);
            check(!native.IsVisible && native.Opacity == 1 && !shell.IsVisible && Find<Control>(shell, "Transition.Full") is null,
                "hiding in the middle of a full zoom leaves neither a flash nor a late host reveal");
            bridge.Run(Intent.Expand);
            await Pump(host, 23);
            bridge.Run(Intent.AutoFold);
            await Wait(host, () => Find<ChatTextEditor>(shell, "Editor") is null, "the restored launcher");
            check(shell.Position == capsulePosition && !native.IsVisible, "Last position remembers both origins after a manual hide in the same chat");
            settings.HasHoverPeek = true;
            settings.CapsuleStyle = CapsuleChoice.Orb;
            await chat.DispatchAsync(() =>
            {
                chat.Data.StartTurn(new UserChatMessage("A fixture", []));
                var answer = new AssistantChatMessage();
                answer.AddSpan(new AssistantChatMessageTextSpan("A short preview"));
                chat.Data.Append(answer);
            });
            await Pump(host, 15);
            var orb = Find<Capsule>(shell, "Capsule")!;
            check(orb.SetPeek(true) && Find<TextBlock>(orb, "Peek")?.IsVisible == true, "a saved chat supports hover preview on an orb");
            check(orb.SetPeek(false) && Find<Button>(orb, "CapsuleHide")?.IsVisible == false &&
                Find<TextBlock>(orb, "CapsuleLabel")?.IsVisible == false && orb.Padding == default,
                "the orb restores its centered artwork and hides both labels immediately after preview");
            bridge.Run(Intent.Expand);
            await Wait(host, () => Find<Capsule>(shell, "Capsule") is null, "finish orb expansion");
            check(shell.GetVisualDescendants().OfType<BufferedMarkdownRenderer>().Any(r => r.StreamingRevealDuration == TimeSpan.Zero),
                "completed Markdown does not run a second reveal when expanding an orb");
        }
        finally
        {
            native.PropertyChanged -= ObserveHost;
            shell.PropertyChanged -= ObserveShell;
            session.Stop(false);
            native.Hide();
        }
    }
}
