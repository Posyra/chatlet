using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using static Posyra.Chatlet.Ui.Kit;

namespace Posyra.Chatlet.Proof;

/// <summary>Fictional reading material behind the real selection bubble. No captured desktop pixels.</summary>
internal static class ScenesArt
{
    public static void Wallpaper(DrawingContext g, Bitmap scene, Rect bounds)
    {
        var size = scene.Size;
        var ratio = Math.Max(bounds.Width/size.Width, bounds.Height/size.Height);
        var source = new Rect((size.Width-bounds.Width/ratio)/2, (size.Height-bounds.Height/ratio)/2,
            bounds.Width/ratio, bounds.Height/ratio);
        g.DrawImage(scene, source, bounds);
    }

    public static void Reading(DrawingContext g, Bitmap scene, Rect bounds)
    {
        var navy = Brush("#283D4A");
        var quiet = Brush("#637882");
        var ink = Brush("#365665");
        var accent = Brush("#107978");
        var face = new Typeface("Georgia");
        var strong = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
        var italic = new Typeface("Georgia", FontStyle.Italic);
        var note = new Rect(36,30,bounds.Width-173,bounds.Height-60);
        g.DrawRectangle(Brush("#FEFCF6"), null, new RoundedRect(note, 14));
        var left = note.X + 38;
        var top = note.Y + 31;
        double Line(string value, double x, double y, Typeface font, double em, IBrush color, bool highlight = false)
        {
            var text = new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, em, color);
            if (highlight) g.DrawRectangle(Brush("#BDE4F6"), null, new Rect(x-2, y-1, text.Width+4, text.Height+3), 3, 3);
            g.DrawText(text, new Point(x, y));
            return x+text.WidthIncludingTrailingWhitespace;
        }
        Line("FIELD NOTES     /     03", left, top, strong, 11, accent);
        Line("The last ferry", left, top+27, face, 32, navy);
        var picture = new Rect(left, top+83, 378, 127);
        using (g.PushClip(new RoundedRect(picture, 7))) Wallpaper(g,scene,picture);
        var y = top+235;
        var x = Line("We reached the pier ", left,y, face, 17, ink);
        x = Line("just as the tide turned",x,y,face,17, navy, true);
        Line(".",x+2,y,face,17,ink);
        Line("A small white boat drifted out of the bay.", left,y+27,face,17,ink);
        Line("We stayed until the lighthouse came on.", left,y+54,face,17,ink);
        g.DrawLine(new Pen(Brush("#DBE3DC"),1),new Point(left,y+105),new Point(left+378,y+105));
        Line("From a notebook found by the sea",left,y+124,italic,14,quiet);
    }
}
