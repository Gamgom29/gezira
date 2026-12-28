using System.Windows.Media.Animation;

namespace Gezira;

/// <summary>Where the horizon and the sun are in the open island, measured from its top left corner.</summary>
public readonly record struct SceneLayout(bool IsFull, double Horizon, double X, double Lift, double Radius, bool IsMoon = false, bool FromRight = true)
{
    public const double Margin = 36, Arc = 104;
}

public sealed partial class AppModel
{
    public DayAxis Axis => new([.. Schedule.Today.Moments.Select(m => Minute(m.Date))],
        [.. Records.Tasks.Where(t => t.Day == Today).SelectMany(t => new[] { t.Start, t.End }).OfType<int>()], OpenSize.Width, SceneLayout.Margin);
    public double AxisX(DateTimeOffset d) => Axis.X(Minute(d));

    /// <summary>The full scene has room for the sun's path. Pages with a lot in them raise the horizon to a band at the top.</summary>
    private bool IsFullScene => tab switch
    {
        Tab.Home => !ShowsWeek && Reading is null, Tab.Prayer or Tab.Focus => true, Tab.Media => media != MediaPage.Youtube, _ => false,
    };

    public SceneLayout Scene
    {
        get
        {
            var full = IsFullScene;
            var line = Notch.Height + (full ? 144 : 30);
            // A song or a timer moves the sun along the line itself, from left to right.
            if (LineProgress is { } f) return new(full, line, SceneLayout.Margin + (OpenSize.Width - 2 * SceneLayout.Margin) * Math.Clamp(f, 0, 1), 0, 9, FromRight: false);
            var x = AxisX(SunTime);
            if (Horizon.IsNight) return new(full, line, x, full ? 18 + 10 * Horizon.Altitude : 14, full ? 11 : 6, IsMoon: true);
            var day = Schedule.Today;
            var up = (SunTime - day[Prayer.Sunrise]) / (day[Prayer.Maghrib] - day[Prayer.Sunrise]);
            // Just under the line it still glows; then it is gone.
            var height = up is >= 0 and <= 1 ? Math.Sin(Math.PI * up) : -0.3 * Math.Min(1, (up < 0 ? -up : up - 1) * 12);
            return new(full, line, x, height * (full ? SceneLayout.Arc : 17), full ? 14 : 7);
        }
    }

    /// <summary>0 to 1 along the line from its left end, when something other than the day moves the sun.</summary>
    public double? LineProgress
    {
        get
        {
            if (Scrub is { } s) return s;
            if (tab == Tab.Media && media == MediaPage.Music && Music.Current is { Duration: > 0 } t) return t.At(Now) / t.Duration;
            // Live radio is always at the end of the line.
            if (tab == Tab.Media && media == MediaPage.Radio) return Radio.IsOn ? 1 : 0;
            return tab != Tab.Focus ? null : FocusMode switch
            {
                FocusMode.Pomodoro => Pomodoro.Countdown.Remaining(Now) / 3600, FocusMode.Timer => Countdown.Remaining(Now) / 3600, _ => Stopwatch.Elapsed(Now) % 3600 / 3600,
            };
        }
    }
}

/// <summary>An eased move that overshoots a little and settles, like a spring.</summary>
public sealed class Spring : EasingFunctionBase
{
    /// <summary>1 never overshoots.</summary>
    public double Damping { get; init; } = 0.85;
    public Spring() => EasingMode = EasingMode.EaseIn;
    protected override Freezable CreateInstanceCore() => new Spring { Damping = Damping };
    protected override double EaseInCore(double t)
    {
        // The rest that is left at the end is spread over the way, so that it lands exactly.
        const double w = 12;
        double At(double u)
        {
            if (Damping >= 1) return 1 - Math.Exp(-w * u) * (1 + w * u);
            var d = w * Math.Sqrt(1 - Damping * Damping);
            return 1 - Math.Exp(-Damping * w * u) * (Math.Cos(d * u) + Damping * w / d * Math.Sin(d * u));
        }
        return At(t) + (1 - At(1)) * t;
    }

    public static void Move(UIElement e, DependencyProperty p, double to, bool animates, double seconds = 0.5, double damping = 0.85)
    {
        if (!animates || Ui.ReducesMotion) { e.BeginAnimation(p, null); e.SetValue(p, to); return; }
        e.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromSeconds(seconds)) { EasingFunction = new Spring { Damping = damping } });
    }
}

/// <summary>The backdrop of the open island: the real sky, the horizon and the ground under it.</summary>
public sealed class Landscape : FrameworkElement
{
    private static DependencyProperty Number(string name) => DependencyProperty.Register(name, typeof(double), typeof(Landscape), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty HorizonProperty = Number("Horizon"), XProperty = Number("X"), LiftProperty = Number("Lift"), RadiusProperty = Number("Radius"), GlowProperty = Number("Glow");

    private readonly AppModel m;
    private readonly Palette c;
    private string page = "", drawn = "";
    private bool calling;
    private DateTime settled;

    public Landscape(Ui u)
    {
        m = u.M; c = u.C;
        IsHitTestVisible = false;
        FlowDirection = FlowDirection.LeftToRight;
        Update(false);
        void Changed() => Update(true);
        m.Updated += Changed;
        u.Done(() => m.Updated -= Changed);
    }

    private void Update(bool animates)
    {
        var s = m.Scene;
        // Dragging and playback follow directly; a change of page moves the horizon.
        var moves = animates && m.Page != page && m.Scrub is null;
        if (moves) settled = DateTime.Now.AddSeconds(0.6);
        if (moves || m.Scrub is not null || DateTime.Now >= settled)
            foreach (var (p, v) in new[] { (HorizonProperty, s.Horizon), (XProperty, s.X), (LiftProperty, s.Lift), (RadiusProperty, s.Radius) }) Spring.Move(this, p, v, moves, 0.6, 0.9);
        page = m.Page;
        if (calling != m.IsCalling)
        {
            calling = m.IsCalling;
            // The horizon breathes for a minute at the call to prayer.
            var a = new DoubleAnimation(0.3, 1, TimeSpan.FromSeconds(1.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            Timeline.SetDesiredFrameRate(a, 24);
            BeginAnimation(GlowProperty, calling && !Ui.ReducesMotion ? a : null);
            SetValue(GlowProperty, calling ? 1.0 : 0.0);
        }
        var key = $"{m.SunTime.Ticks} {m.Tab} {m.Media} {m.ShowsWeek} {m.Reading is null} {m.Prefs.Look} {m.Prefs.CityId} {m.Prefs.HijriShift} {m.Next.Prayer} {m.LineProgress is null} {m.Axis.Start} {m.Axis.End}";
        if (key != drawn) { drawn = key; InvalidateVisual(); }
    }

    private static readonly (double X, double Y, double R, double A)[] Stars = MakeStars();
    private static (double, double, double, double)[] MakeStars()
    {
        // The same stars every night.
        ulong seed = 7;
        double Next() { seed = unchecked(seed * 6364136223846793005 + 1442695040888963407); return (double)(seed >> 33) / (uint.MaxValue >> 1); }
        return [.. Enumerable.Range(0, 70).Select(_ => (Next(), 34 + Next() * 120, 0.5 + Next() * 0.7, 0.35 + Next() * 0.6))];
    }

    internal static Brush Gradient(Color[] colors, double[] stops, bool vertical = true)
    {
        var g = new GradientStopCollection(colors.Zip(stops, (a, b) => new GradientStop(a, b)));
        var l = new LinearGradientBrush(g, default, vertical ? new(0, 1) : new(1, 0));
        l.Freeze();
        return l;
    }

    /// <summary>A soft round light.</summary>
    internal static void Light(DrawingContext d, Point p, double r, Color color, double inner, double middle = double.NaN)
    {
        Color A(double a) => Color.FromArgb((byte)(a * 255), color.R, color.G, color.B);
        var g = new RadialGradientBrush(new GradientStopCollection([new(A(inner), 0), new(A(double.IsNaN(middle) ? inner * 0.28 : middle), 0.5), new(A(0), 1)]));
        g.Freeze();
        d.DrawEllipse(g, null, p, r, r);
    }

    internal static Geometry Moon(Point p, double r)
    {
        var g = Geometry.Combine(new EllipseGeometry(p, r, r), new EllipseGeometry(new(p.X - r * 0.58, p.Y - r * 0.3), r * 0.86, r * 0.86), GeometryCombineMode.Exclude, null);
        g.Freeze();
        return g;
    }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, line = (double)GetValue(HorizonProperty), x = (double)GetValue(XProperty), lift = (double)GetValue(LiftProperty), radius = (double)GetValue(RadiusProperty);
        if (w <= 0) return;
        var s = m.Scene;
        var look = m.Prefs.Look;
        var strip = m.Notch.Height;
        var k = new SkyColors(m.SunTime, m.Schedule);
        var sunColor = Palette.Of(k.Sun);
        var sun = Palette.Solid(sunColor);
        var center = new Point(x, line - lift);
        // A song's sun sits on the line; the real one goes behind it.
        var onLine = !s.FromRight;

        // The sky
        d.PushClip(new RectangleGeometry(new(0, 0, w, Math.Max(0, line))));
        if (look == Look.Sky)
            d.DrawRectangle(Gradient([Colors.Black, Palette.Of(k.Top), Palette.Of(k.Middle), Palette.Of(k.Low)], [0, 0.26, 0.66, 1]), null, new(0, strip, w, Math.Max(1, line - strip)));
        if (look != Look.White && k.Stars > 0.01)
            foreach (var t in Stars) if (t.Y < line - 6) d.DrawEllipse(Palette.Hex(0xFFFFFF, Math.Round(t.A * k.Stars * 0.9, 2)), null, new(t.X * w, t.Y), t.R, t.R);
        Light(d, center, s.IsFull ? 110 : 70, sunColor, look == Look.White ? 0.6 : 0.5, 0.14);
        // The strip with the words stays dark.
        if (look is Look.Sky or Look.Black) d.DrawRectangle(Gradient([Colors.Black, Color.FromArgb(0, 0, 0, 0)], [0.55, 1]), null, new(0, 0, w, strip * 1.5));
        d.Pop();

        d.DrawRectangle(look == Look.Sky ? Palette.Solid(Palette.Of(k.Ground)) : c.Card, null, new(0, line, w, Math.Max(0, h - line)));

        // The sun's path from sunrise to Maghrib
        var day = m.Schedule.Today;
        if (s.IsFull && !onLine && !s.IsMoon)
        {
            double a = m.AxisX(day[Prayer.Maghrib]), b = m.AxisX(day[Prayer.Sunrise]);
            var g = new StreamGeometry();
            using (var q = g.Open())
                for (var i = 0; i <= 60; i++)
                {
                    var p = new Point(a + (b - a) * i / 60, line - Math.Sin(Math.PI * i / 60) * SceneLayout.Arc);
                    if (i == 0) q.BeginFigure(p, false, false); else q.LineTo(p, true, true);
                }
            d.DrawGeometry(null, new Pen(Palette.Fade(c.Ink, 0.3), 1.5) { DashStyle = new([0.3, 4], 0), DashCap = PenLineCap.Round, StartLineCap = PenLineCap.Round }, g);
        }

        void Disc(double shadow)
        {
            Light(d, center, radius + shadow * 1.8, sunColor, 0.85, 0.4);
            if (s.IsMoon) d.DrawGeometry(sun, null, Moon(center, radius)); else d.DrawEllipse(sun, null, center, radius, radius);
        }
        if (!onLine)
        {
            d.PushClip(new RectangleGeometry(new(0, 0, w, Math.Max(0, line))));
            Disc(radius * 0.8);
            d.Pop();
        }

        var glow = (double)GetValue(GlowProperty);
        if (glow > 0)
        {
            var low = Palette.Of(k.Low);
            Color A(double a) => Color.FromArgb((byte)(a * glow * 255), low.R, low.G, low.B);
            d.DrawRectangle(Gradient([A(0), A(0.35), A(0.95), A(0.35), A(0)], [0, 0.3, 0.5, 0.7, 1]), null, new(0, line - 26, w, 52));
        }

        // The line, and what has passed of it
        d.DrawRectangle(Palette.Fade(c.Ink, 0.3), null, new(0, line - 0.75, w, 1.5));
        d.DrawRectangle(sun, null, s.FromRight ? new(Math.Clamp(x, 0, w), line - 1.25, Math.Max(0, w - x), 2.5) : new(0, line - 1.25, Math.Max(0, x), 2.5));

        if (s.IsFull && m.Tab is Tab.Home or Tab.Prayer && s.IsFull)
        {
            double? from = null, to = null;
            if (m.RamadanDay is not null)
            {
                from = m.AxisX(day[Prayer.Maghrib]); to = m.AxisX(day[Prayer.Fajr]);
                Color B(Prayer p) => ((SolidColorBrush)c.Sky(p)).Color;
                d.PushOpacity(0.55);
                d.DrawRoundedRectangle(Gradient([B(Prayer.Maghrib), B(Prayer.Asr), B(Prayer.Fajr)], [0, 0.5, 1], false), null, new(from.Value, line - 3, to.Value - from.Value, 6), 3, 3);
                d.Pop();
            }
            foreach (var t in day.Moments)
            {
                var next = t == m.Next;
                var r = next ? 5 : 3.5;
                d.DrawEllipse(t.Date <= m.Now || next ? c.Sky(t.Prayer) : Palette.Hex(0xB8B8B8), null, new(m.AxisX(t.Date), line), r, r);
            }
            void Badge(string symbol, Prayer p, double at) { d.DrawEllipse(c.Sky(p), null, new(at, line), 9.5, 9.5); Icons.Draw(d, symbol, new(at, line), 12, c.OnAccent); }
            if (from is { } f) Badge(FastPhase.Fasting.Symbol(), Prayer.Maghrib, f);
            if (to is { } u) Badge(FastPhase.Suhoor.Symbol(), Prayer.Fajr, u);
        }
        if (onLine) Disc(6); else d.DrawRoundedRectangle(sun, null, new(x - 1.5, line - 5.5, 3, 11), 1.5, 1.5);
    }
}

/// <summary>The island's signature: a thin line of sky along the closed island's edge, with the sun where it really is.</summary>
public sealed class HorizonLine : FrameworkElement
{
    public static readonly DependencyProperty GlowProperty = DependencyProperty.Register("Glow", typeof(double), typeof(HorizonLine), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    private readonly AppModel m;
    private bool calling;
    private object? drawn;

    public HorizonLine(AppModel model)
    {
        m = model;
        IsHitTestVisible = false;
        FlowDirection = FlowDirection.LeftToRight;
        m.Updated += Update;
        Update();
    }

    private void Update()
    {
        var key = (m.Horizon, m.Prefs.CityId, m.Fast?.Phase);
        if (!key.Equals(drawn)) { drawn = key; InvalidateVisual(); }
        if (calling == m.IsCalling) return;
        calling = m.IsCalling;
        var a = new DoubleAnimation(0.35, 1, TimeSpan.FromSeconds(1.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        Timeline.SetDesiredFrameRate(a, 24);
        BeginAnimation(GlowProperty, calling && !Ui.ReducesMotion ? a : null);
        SetValue(GlowProperty, calling ? 1.0 : 0.0);
    }

    /// <summary>The bottom edge, from its right side to its left. The day runs right to left like the text.</summary>
    private static StreamGeometry Edge(double l, double r, double y, double c)
    {
        var g = new StreamGeometry();
        using var s = g.Open();
        s.BeginFigure(new(r, y - c), false, false);
        s.QuadraticBezierTo(new(r, y), new(r - c, y), true, true);
        s.LineTo(new(l + c, y), true, true);
        s.QuadraticBezierTo(new(l, y), new(l, y - c), true, true);
        return g;
    }

    /// <summary>The element is as wide as the island and as high; it draws a little outside of itself.</summary>
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, radius = Math.Min(11, h / 2);
        if (w < 40) return;
        var o = m.Horizon;
        var c = Palette.Dark;
        Color Of(Prayer p, double a = 1) { var b = ((SolidColorBrush)c.Sky(p)).Color; return Color.FromArgb((byte)(a * 255), b.R, b.G, b.B); }
        double left = radius, right = w - radius;
        double X(double p) => right - (right - left) * p;
        // Dissolves into the corners instead of ending abruptly.
        Brush Sky(double alpha)
        {
            var marks = o.Marks.Select(k => (At: 1 - k.At, k.Prayer)).OrderBy(k => k.At).ToList();
            var stops = new GradientStopCollection();
            foreach (var at in marks.Select(k => k.At).Concat([0.08, 0.17, 0.83, 0.92]).Distinct().Order())
            {
                var i = Math.Max(0, marks.FindLastIndex(k => k.At <= at));
                var n = Math.Min(i + 1, marks.Count - 1);
                var t = marks[n].At > marks[i].At ? (at - marks[i].At) / (marks[n].At - marks[i].At) : 0;
                Color a = Of(marks[i].Prayer), b = Of(marks[n].Prayer);
                var fade = Math.Clamp(Math.Min((at - 0.08) / 0.09, (0.92 - at) / 0.09), 0, 1);
                byte Mix(byte p, byte q) => (byte)(p + (q - p) * Math.Clamp(t, 0, 1));
                stops.Add(new(Color.FromArgb((byte)(255 * alpha * fade), Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B)), at));
            }
            return new LinearGradientBrush(stops, new(0, 0), new(w, 0)) { MappingMode = BrushMappingMode.Absolute };
        }
        Pen P(double alpha, double width) => new(Sky(alpha), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var edge = Edge(-1, w + 1, h + 1, radius + 1);
        var glow = (double)GetValue(GlowProperty);
        if (glow > 0) foreach (var (width, alpha) in new[] { (26.0, 0.05), (20, 0.07), (14, 0.1), (9, 0.18), (5, 0.35) }) d.DrawGeometry(null, P(alpha * glow, width), edge);
        d.DrawGeometry(null, P(glow > 0 ? 1 : 0.32, 2), edge);
        var x = X(o.Progress);
        // Everything to the right of the sun has passed.
        d.PushClip(new RectangleGeometry(new(x, -10, w + 20 - x, h + 40)));
        d.DrawGeometry(null, P(1, 2), edge);
        d.Pop();
        if (m.Fast?.Phase == FastPhase.Fasting && o.Marks.FirstOrDefault(k => k.Prayer == Prayer.Maghrib) is { At: > 0 } mark) d.DrawEllipse(c.Sky(Prayer.Maghrib), null, new(X(mark.At), h + 1), 2.75, 2.75);
        // The higher the real sun is, the further it hangs out.
        var p = new Point(x, h + 1 + 3.5 * o.Altitude);
        d.DrawEllipse(Brushes.Black, null, p, 6, 6);
        var part = (o.Marks.LastOrDefault(k => k.At <= o.Progress) is { } last && o.Marks.Any(k => k.At <= o.Progress) ? last : o.Marks[0]).Prayer;
        Landscape.Light(d, p, 9.5, Of(part), 0.8, 0.35);
        if (o.IsNight) d.DrawGeometry(c.Sky(part), null, Landscape.Moon(p, 4.5)); else d.DrawEllipse(c.Sky(part), null, p, 4.5, 4.5);
    }
}
