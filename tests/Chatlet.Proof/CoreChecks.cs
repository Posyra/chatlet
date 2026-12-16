using Avalonia;
using Everywhere.Chat;
using Everywhere.I18N;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Proof;

internal static class CoreChecks
{
    public static void Run(Action<bool,string> check)
    {
        var s = new ChatletSettings();
        check(s.Resolve(Scene.Activation, false) == ViewChoice.Full && s.Resolve(Scene.Selection, false) == ViewChoice.Bubble &&
            s.Resolve(Scene.Screenshot, false) == ViewChoice.Bubble, "only contextual opens route to bubbles by default");
        foreach (var scenario in Enum.GetValues<Scene>())
        {
            var before = Enum.GetValues<Scene>().ToDictionary(item => item, s.Choice);
            foreach (var mode in Enum.GetValues<ViewChoice>())
            {
                s.Choose(scenario, mode);
                s.ManualView = ViewChoice.Capsule;
                check(s.Resolve(scenario, false) == (mode == ViewChoice.Remember ? ViewChoice.Capsule : mode) &&
                    s.Resolve(scenario, true) == ViewChoice.Full && before.All(pair => pair.Key == scenario || s.Choice(pair.Key) == pair.Value),
                    $"independent scene {scenario} · {mode} · protected full chat");
            }
            s.IsAutomatic = false;
            check(s.Resolve(scenario, false) == ViewChoice.Full, $"manual override {scenario}");
            s.IsAutomatic = true;
        }
        FileAttachment Picture(string label) => new(new DirectLocaleKey(label), "Framelet.png", "", "image/png");
        using var selection = new TextSelectionAttachment("sample");
        check(Scenes.Attachment(selection, true) == Scene.Selection && Scenes.Attachment(Picture("test"), false, CaptureKind.Screenshot) == Scene.Screenshot,
            "host screenshot and selection stay distinct");
        check(Scenes.Attachment(Picture("Framelet"), true) == Scene.FrameletSend && Scenes.Attachment(Picture("帧贴"), false) == Scene.FrameletDraft &&
            Scenes.Attachment(Picture("Framelet.png"), false) == Scene.Image, "companion image labels are exact in both languages, independent of path");
        check(Scenes.Fallback(true, true, true) == Scene.Activation && Scenes.Fallback(false, true, true) == Scene.Temporary &&
            Scenes.Fallback(false, false, true) == Scene.Resume && Scenes.Fallback(false, false, false) == Scene.Fresh, "fallback precedence");
        check(FollowUp.Append("keep  ", "draft") == "keep  \ndraft" && FollowUp.Append(null,"一\r\n二",true) == "> 一\n> 二\n\n" &&
            FollowUp.Append(new string('a',99999), "x") is null, "prompts append without trim, truncation or submission");
        check(Dock.Parse("10,14,NaN,1") is null && Dock.Parse("0,1,1.1,2") is null && Dock.Parse("1,2,0.2,0.9") == new Dock(new(1,2),.2,.9),
            "dock persistence is invariant and rejects invalid coordinates");
        var desktop = new Desktop(new(0,0,1600,900), 1);
        var bubble = new Size(380,340);
        check(desktop.Locate(bubble, 16, AnchorChoice.Chat, null, 18, null, new(50, 50, 700, 700)).X == 768 &&
            desktop.Locate(bubble, 16, AnchorChoice.Chat, null, 18, null, new(700, 50, 800, 700)).X == 302,
            "chat-relative placement prefers an unobstructed side before overlapping the old frame");
        foreach (var scale in new[] { 1, 1.25, 1.5, 1.75, 2, 3 })
        {
            var rng = new Random(412);
            var valid = true;
            var paired = true;
            for (var i=0; i<2500; i++)
            {
                var bounds = new PixelRect(rng.Next(-4100,1200),rng.Next(-3200,800),rng.Next(260,4100),rng.Next(226,2200));
                var screen = new Desktop(bounds,scale);
                var margin = rng.Next(65);
                var size = screen.Fit(new Size(rng.Next(320,881),rng.Next(278,1051)),margin);
                var capsule = screen.Fit(new Size(175,44),margin);
                var point = new PixelPoint(rng.Next(bounds.X-99,bounds.Right+99),rng.Next(bounds.Y-99,bounds.Bottom+99));
                var snap = screen.Snap(point,size,margin,rng.Next(81));
                var dock = Dock.Parse(screen.Remember(snap.Point,size,margin).Encode());
                var pair = new CompactOrigins();
                var launcher = screen.TravelFor(capsule, margin).At(rng.NextDouble(), rng.NextDouble());
                var firstFold = pair.Resolve(screen, ViewChoice.Capsule, capsule, margin, snap.Point, size);
                paired &= firstFold == screen.TravelFor(capsule, margin).Clamp(snap.Point);
                pair.Remember(screen, ViewChoice.Capsule, launcher, capsule, margin, moved: true);
                var opened = pair.Resolve(screen, ViewChoice.Bubble, size, margin, launcher, capsule);
                pair.Remember(screen, ViewChoice.Bubble, opened, size, margin);
                var home = pair.Resolve(screen, ViewChoice.Capsule, capsule, margin, opened, size);
                paired &= launcher == home && pair.Resolve(screen, ViewChoice.Bubble, size, margin, home, capsule) == opened;
                pair.Remember(screen, ViewChoice.Bubble, snap.Point, size, margin, moved: true);
                paired &= pair.Resolve(screen, ViewChoice.Capsule, capsule, margin, snap.Point, size) == launcher;
                pair.Remember(screen, ViewChoice.Capsule, firstFold, capsule, margin, moved: true);
                paired &= pair.For(ViewChoice.Bubble) is null;
                pair.Reset();
                paired &= pair.For(ViewChoice.Capsule) is null;
                var folded = screen.Resize(snap.Point,size,capsule,margin);
                var expanded = screen.Resize(folded,capsule,size,margin);
                valid &= screen.Locate(size,margin,AnchorChoice.Last,null,13,dock,default) == snap.Point;
                valid &= Math.Abs(expanded.X-snap.Point.X)<=1 && Math.Abs(expanded.Y-snap.Point.Y)<=1;
                foreach (var anchor in Enum.GetValues<AnchorChoice>())
                {
                    var p = screen.Locate(size,margin,anchor,point,18,dock,new PixelRect(-250,80,800,700));
                    valid &= p.X >= bounds.X && p.Y >= bounds.Y && p.X + screen.Px(size.Width) <= bounds.Right && p.Y + screen.Px(size.Height) <= bounds.Bottom;
                }
                if (!valid) throw new InvalidOperationException($"Counterexample {screen} {size} {margin} {snap.Point} {folded} {expanded}");
            }
            check(paired, $"2,500 independently moved bubble/capsule origins return to their exact points at {scale:P0}");
            check(valid,$"2,500 randomized docking and fold round trips at {scale:P0} scale");
        }
    }
}
