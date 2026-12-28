namespace Gezira;

/// <summary>Icons keep the names the Mac app saves with habits and the companion, drawn here from the fonts of Windows or as shapes.</summary>
public static class Icons
{
    private static readonly FontFamily Fluent = new("Segoe Fluent Icons, Segoe MDL2 Assets"), Emoji = new("Segoe UI Emoji");

    private static readonly Dictionary<string, int> Glyphs = new()
    {
        ["plus"] = 0xE710, ["minus"] = 0xE738, ["xmark"] = 0xE711, ["checkmark"] = 0xE73E, ["checkmark.circle.fill"] = 0xEC61, ["checkmark.seal.fill"] = 0xEC61,
        ["circle"] = 0xEA3A, ["xmark.circle"] = 0xEA39, ["xmark.circle.fill"] = 0xEB90, ["minus.circle.fill"] = 0xE738, ["trash"] = 0xE74D,
        ["gearshape.fill"] = 0xE713, ["pin"] = 0xE718, ["pin.fill"] = 0xE77A, ["chevron.left"] = 0xE76B, ["chevron.right"] = 0xE76C,
        ["arrow.clockwise"] = 0xE72C, ["arrow.counterclockwise"] = 0xE777, ["arrow.up.right"] = 0xE8A7, ["arrow.down.left"] = 0xE896, ["arrow.down.right"] = 0xE898,
        ["square.and.arrow.up"] = 0xE72D, ["lock.fill"] = 0xE72E, ["lock"] = 0xE72E, ["link"] = 0xE71B, ["speaker.wave.3.fill"] = 0xE767, ["speaker.fill"] = 0xE74F,
        ["mic.fill"] = 0xE720, ["camera.viewfinder"] = 0xE722, ["camera"] = 0xE722, ["calendar"] = 0xE787, ["calendar.badge.plus"] = 0xE787, ["clock.fill"] = 0xE823, ["clock"] = 0xE823,
        ["timer"] = 0xE916, ["house.fill"] = 0xE80F, ["circle.lefthalf.filled"] = 0xE793, ["eyedropper"] = 0xEF3C, ["doc.on.doc"] = 0xE8C8, ["folder"] = 0xE8B7, ["doc"] = 0xE8A5,
        ["book.closed.fill"] = 0xE82D, ["dot.radiowaves.left.and.right"] = 0xE95A, ["antenna"] = 0xEC05, ["airpods.pro"] = 0xE7F6, ["gamecontroller"] = 0xE7FC, ["display"] = 0xE7F4,
        ["cpu"] = 0xEEA1, ["memorychip"] = 0xE964, ["square.3.layers.3d"] = 0xE950, ["network"] = 0xE968, ["waveform"] = 0xE9D9, ["chart.xyaxis.line"] = 0xE9D2, ["chart.line.uptrend.xyaxis"] = 0xE9D2,
        ["chart.bar.fill"] = 0xE9D9, ["heart.fill"] = 0xEB52, ["exclamationmark.triangle.fill"] = 0xE7BA, ["eye.fill"] = 0xE890, ["record.circle"] = 0xE7C8, ["globe"] = 0xE774,
        ["safari"] = 0xE774, ["play.rectangle.fill"] = 0xE786, ["checklist"] = 0xE9D5, ["laptopcomputer"] = 0xE7F8, ["square.grid.3x3.fill"] = 0xE80A, ["text.viewfinder"] = 0xE9A6,
        ["menubar.dock.rectangle"] = 0xE7F4, ["rectangle.on.rectangle.angled"] = 0xE8C8, ["target"] = 0xF272, ["percent"] = 0xE94C, ["number"] = 0xE8EF,
        ["point.bottomleft.forward.to.point.topright.scurvepath"] = 0xE805, ["arrow.triangle.2.circlepath.camera"] = 0xE89E, ["arrow.left.and.right"] = 0xE8AB,
        ["repeat"] = 0xE8EE, ["tray.and.arrow.down.fill"] = 0xE896, ["paintpalette"] = 0xE790, ["envelope"] = 0xE715, ["phone.down.fill"] = 0xE8EA, ["star"] = 0xE734,
        ["figure.walk"] = 0xE805, ["photo"] = 0xE91B, ["history"] = 0xE81C, ["music.note.list"] = 0xE8D6, ["harddisk"] = 0xEDA2, ["power"] = 0xE7E8, ["info"] = 0xE946,
    };

    private static readonly Dictionary<string, int> Pictures = new()
    {
        ["sparkles"] = 0x2728, ["star.fill"] = 0x2B50, ["leaf.fill"] = 0x1F343, ["flame.fill"] = 0x1F525, ["drop.fill"] = 0x1F4A7, ["cloud.fill"] = 0x2601, ["bolt.fill"] = 0x26A1,
        ["pawprint.fill"] = 0x1F43E, ["cat.fill"] = 0x1F431, ["dog.fill"] = 0x1F436, ["bird.fill"] = 0x1F426, ["fish.fill"] = 0x1F41F, ["tortoise.fill"] = 0x1F422, ["hare.fill"] = 0x1F407,
        ["ladybug.fill"] = 0x1F41E, ["face.smiling"] = 0x1F642, ["hands.clap.fill"] = 0x1F44F, ["cup.and.saucer.fill"] = 0x2615, ["book.fill"] = 0x1F4D6, ["crown.fill"] = 0x1F451,
        ["balloon.fill"] = 0x1F388, ["figure.run"] = 0x1F3C3, ["dumbbell.fill"] = 0x1F3CB, ["bed.double.fill"] = 0x1F6CF, ["fork.knife"] = 0x1F374, ["pills.fill"] = 0x1F48A,
        ["brain.head.profile"] = 0x1F9E0, ["pencil"] = 0x270F, ["banknote.fill"] = 0x1F4B5, ["car.fill"] = 0x1F697, ["football.fill"] = 0x26BD, ["umbrella.fill"] = 0x2602,
        ["circle.hexagongrid.fill"] = 0x1F4FF, ["iphone.slash"] = 0x1F4F5,
    };

    private const string Crescent = "M 20.5,14.6 A 9,9 0 1 1 10.2,3.2 A 7.2,7.2 0 0 0 20.5,14.6 Z";
    private const string HalfSun = "M 5.5,16 A 6.5,6.5 0 0 1 18.5,16 Z";
    private const string Star4 = "M 18.6,2.2 L 19.5,5 L 22.3,5.9 L 19.5,6.8 L 18.6,9.6 L 17.7,6.8 L 14.9,5.9 L 17.7,5 Z";

    /// <summary>Filled shapes, then lines, in a box of 24.</summary>
    private static readonly Dictionary<string, (string Fill, string Lines)> Shapes = new()
    {
        ["sun.max.fill"] = ("M 12,7 A 5,5 0 1 1 11.99,7 Z", "M 12,1.6 V 3.8 M 12,20.2 V 22.4 M 1.6,12 H 3.8 M 20.2,12 H 22.4 M 4.6,4.6 L 6.2,6.2 M 17.8,17.8 L 19.4,19.4 M 4.6,19.4 L 6.2,17.8 M 17.8,6.2 L 19.4,4.6"),
        ["sun.min.fill"] = ("M 12,7 A 5,5 0 1 1 11.99,7 Z", "M 12,3 V 3.1 M 12,20.9 V 21 M 3,12 H 3.1 M 20.9,12 H 21 M 5.6,5.6 L 5.7,5.7 M 18.3,18.3 L 18.4,18.4 M 5.6,18.4 L 5.7,18.3 M 18.3,5.7 L 18.4,5.6"),
        ["sun.haze.fill"] = (HalfSun, "M 2,16 H 22 M 5,19.4 H 19 M 9,22.6 H 15 M 12,4.4 V 6.4 M 4.4,8.4 L 5.8,9.8 M 19.6,8.4 L 18.2,9.8"),
        ["sunrise.fill"] = (HalfSun, "M 2,19.6 H 22 M 12,1.6 V 7 M 9.4,4 L 12,1.6 L 14.6,4 M 3.2,9.6 L 4.8,11 M 20.8,9.6 L 19.2,11"),
        ["sunset.fill"] = (HalfSun, "M 2,19.6 H 22 M 12,1.4 V 6.8 M 9.4,4.4 L 12,6.8 L 14.6,4.4 M 3.2,9.6 L 4.8,11 M 20.8,9.6 L 19.2,11"),
        ["moon.fill"] = (Crescent, ""),
        ["moon.stars.fill"] = (Crescent + " " + Star4, ""),
        ["moon.zzz.fill"] = (Crescent, "M 15,3 H 20 L 15,8.4 H 20"),
        ["circle.fill"] = ("M 12,2 A 10,10 0 1 1 11.99,2 Z", ""),
        ["play.fill"] = ("M 6,3.4 Q 6,2 7.3,2.7 L 20.6,10.8 Q 22,12 20.6,13.2 L 7.3,21.3 Q 6,22 6,20.6 Z", ""),
        ["pause.fill"] = ("M 5,3 H 9.6 V 21 H 5 Z M 14.4,3 H 19 V 21 H 14.4 Z", ""),
        ["stop.fill"] = ("M 5.5,4 H 18.5 Q 20,4 20,5.5 V 18.5 Q 20,20 18.5,20 H 5.5 Q 4,20 4,18.5 V 5.5 Q 4,4 5.5,4 Z", ""),
        ["forward.end.fill"] = ("M 4,4 L 16.6,11.2 Q 17.8,12 16.6,12.8 L 4,20 Z M 18,4 H 20.6 V 20 H 18 Z", ""),
        ["backward.end.fill"] = ("M 20,4 L 7.4,11.2 Q 6.2,12 7.4,12.8 L 20,20 Z M 3.4,4 H 6 V 20 H 3.4 Z", ""),
        ["music.note"] = ("M 9,4.6 L 20,2 V 16.4 A 3.4,3 0 1 1 17.6,13.6 V 7 L 11.4,8.5 V 18.6 A 3.4,3 0 1 1 9,15.8 Z", ""),
        ["mic.slash.fill"] = ("M 9,5 A 3,3 0 0 1 15,5 V 11 A 3,3 0 0 1 9,11 Z", "M 5.4,10.6 A 6.6,6.6 0 0 0 18.6,10.6 M 12,17.4 V 21 M 3.4,2.6 L 20.6,21.4"),
        ["battery.100percent.bolt"] = ("M 4,9 H 18 V 15 H 4 Z", "M 1.6,6.6 H 20.4 V 17.4 H 1.6 Z M 22.8,10.4 V 13.6"),
        ["snake"] = ("M 20,4.5 A 1.6,1.6 0 1 1 19.99,4.5 Z", "M 19,6 H 9 A 3.5,3.5 0 0 0 9,13 H 15 A 3.2,3.2 0 0 1 15,19.4 H 4"),
        ["xo"] = ("", "M 3,3 L 10,10 M 10,3 L 3,10 M 21,17.5 A 3.7,3.7 0 1 1 20.99,17.4"),
        ["battery.75percent"] = ("M 4,9 H 14 V 15 H 4 Z", "M 1.6,6.6 H 20.4 V 17.4 H 1.6 Z M 22.8,10.4 V 13.6"),
        ["battery.50percent"] = ("M 4,9 H 11 V 15 H 4 Z", "M 1.6,6.6 H 20.4 V 17.4 H 1.6 Z M 22.8,10.4 V 13.6"),
        ["battery.25percent"] = ("M 4,9 H 7.4 V 15 H 4 Z", "M 1.6,6.6 H 20.4 V 17.4 H 1.6 Z M 22.8,10.4 V 13.6"),
    };
    private static readonly Dictionary<string, (Geometry? Fill, Geometry? Lines)> Parsed = [];

    public static bool Knows(string symbol) => Glyphs.ContainsKey(symbol) || Pictures.ContainsKey(symbol) || Shapes.ContainsKey(symbol);

    public static FrameworkElement Make(string symbol, double size, Brush color)
    {
        if (Shapes.ContainsKey(symbol))
        {
            var side = size * 1.22;
            return new Drawn(symbol, color) { Width = side, Height = side, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }
        var isPicture = Pictures.TryGetValue(symbol, out var code);
        if (!isPicture && !Glyphs.TryGetValue(symbol, out code)) code = 0xE734;
        return new TextBlock
        {
            Text = char.ConvertFromUtf32(code), FontFamily = isPicture ? Emoji : Fluent, FontSize = size * (isPicture ? 1.12 : 1.16), Foreground = color, FlowDirection = FlowDirection.LeftToRight,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
        };
    }

    /// <summary>Draws a shape into another drawing.</summary>
    public static void Draw(DrawingContext d, string symbol, Point center, double side, Brush color)
    {
        if (!Shapes.TryGetValue(symbol, out var s))
        {
            var isPicture = Pictures.TryGetValue(symbol, out var code);
            if (!isPicture) code = Glyphs.GetValueOrDefault(symbol, 0xE734);
            var t = new FormattedText(char.ConvertFromUtf32(code), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(isPicture ? "Segoe UI Emoji" : "Segoe Fluent Icons"), side, color, 1);
            d.DrawText(t, new(center.X - t.Width / 2, center.Y - t.Height / 2));
            return;
        }
        if (!Parsed.TryGetValue(symbol, out var g))
        {
            static Geometry? Parse(string p) { if (p.Length == 0) return null; var r = Geometry.Parse(p); if (r is StreamGeometry { IsFrozen: false } q) { q.FillRule = FillRule.Nonzero; q.Freeze(); } return r; }
            Parsed[symbol] = g = (Parse(s.Fill), Parse(s.Lines));
        }
        d.PushTransform(new MatrixTransform(side / 24, 0, 0, side / 24, center.X - side / 2, center.Y - side / 2));
        if (g.Fill is not null) d.DrawGeometry(color, null, g.Fill);
        if (g.Lines is not null) d.DrawGeometry(null, new Pen(color, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g.Lines);
        d.Pop();
    }

    private sealed class Drawn(string symbol, Brush color) : FrameworkElement
    {
        protected override void OnRender(DrawingContext d) => Draw(d, symbol, new(ActualWidth / 2, ActualHeight / 2), Math.Min(ActualWidth, ActualHeight), color);
    }
}
