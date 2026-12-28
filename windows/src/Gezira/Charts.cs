using System.Globalization;
using System.Windows.Automation;

namespace Gezira;

/// <summary>The last seven days in the style chosen in settings. Oldest on the left, today on the right.</summary>
public sealed class WeekChart : FrameworkElement
{
    private double[] values = [];
    private string[] days = [];
    private ChartStyle style;
    private Brush color = Brushes.White;
    private readonly Palette c;
    private static readonly string[] Letters = ["ح", "ن", "ث", "ر", "خ", "ج", "س"];

    public WeekChart(Palette palette) { c = palette; FlowDirection = FlowDirection.LeftToRight; AutomationProperties.SetName(this, "آخر سبع أيام"); }

    public void Update(double[] v, string[] d, ChartStyle s, Brush b)
    {
        (values, days, style, color) = (v, d, s, b);
        AutomationProperties.SetItemStatus(this, string.Join("، ", v.Select(x => $"{(int)(x * 100)}%")));
        InvalidateVisual();
    }

    /// <summary>A smooth line that never overshoots its values.</summary>
    public static Geometry Trend(IReadOnlyList<double> values, Rect r, double top, bool closed)
    {
        var g = new StreamGeometry();
        if (values.Count < 2) return g;
        Point P(int i) => new(r.Left + r.Width * i / (values.Count - 1), r.Bottom - r.Height * Math.Clamp(values[i] / Math.Max(top, 0.0001), 0, 1));
        using (var s = g.Open())
        {
            s.BeginFigure(P(0), closed, closed);
            for (var i = 1; i < values.Count; i++)
            {
                Point a = P(i - 1), b = P(i);
                var m = (a.X + b.X) / 2;
                s.BezierTo(new(m, a.Y), new(m, b.Y), b, true, true);
            }
            if (closed) { s.LineTo(r.BottomRight, false, false); s.LineTo(r.BottomLeft, false, false); }
        }
        g.Freeze();
        return g;
    }

    public static void DrawTrend(DrawingContext d, IReadOnlyList<double> values, Rect r, double top, Brush color, double line = 1.8, double fill = 0.4)
    {
        var k = ((SolidColorBrush)color).Color;
        if (fill > 0) d.DrawGeometry(Landscape.Gradient([Color.FromArgb((byte)(fill * 255), k.R, k.G, k.B), Color.FromArgb(0, k.R, k.G, k.B)], [0, 1]), null, Trend(values, r, top, true));
        d.DrawGeometry(null, new Pen(color, line) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Trend(values, r, top, false));
    }

    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = Math.Max(4, ActualHeight - 18);
        var n = values.Length;
        if (n == 0 || w < 10) return;
        var cell = w / n;
        if (style == ChartStyle.Line) DrawTrend(d, values, new(cell / 2, 3, w - cell, Math.Max(1, h - 6)), 1, color);
        for (var i = 0; i < n; i++)
        {
            var x = cell * (i + 0.5);
            if (style == ChartStyle.Bars)
            {
                var b = Math.Max(3, cell - 6);
                d.DrawRoundedRectangle(Palette.Fade(color, 0.18), null, new(x - b / 2, 0, b, h), 2, 2);
                var t = Math.Max(2, h * values[i]);
                d.DrawRoundedRectangle(color, null, new(x - b / 2, h - t, b, t), 2, 2);
            }
            else if (style == ChartStyle.Rings)
            {
                var r = Math.Max(2, Math.Min(cell - 2, h) / 2 - 1.5);
                d.DrawEllipse(null, new Pen(Palette.Fade(color, 0.2), 2.5), new(x, h / 2), r, r);
                Arc(d, new(x, h / 2), r, values[i], new Pen(color, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
            }
            var last = i == n - 1;
            var letter = new FormattedText(DayKey.Date(days[i]) is { } date ? Letters[(int)date.DayOfWeek] : "", CultureInfo.InvariantCulture, FlowDirection.RightToLeft,
                new Typeface(Ui.Font, FontStyles.Normal, last ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), 9.5, last ? c.Ink : c.Ink2, 1);
            // Right-to-left text is drawn to the left of its point.
            d.DrawText(letter, new(x + letter.Width / 2, h + 1));
        }
    }

    public static void Arc(DrawingContext d, Point c, double r, double v, Pen pen)
    {
        if (v >= 0.999) { d.DrawEllipse(null, pen, c, r, r); return; }
        if (v <= 0.001) return;
        var a = v * 2 * Math.PI;
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(new(c.X, c.Y - r), false, false);
            s.ArcTo(new(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new(r, r), 0, v > 0.5, SweepDirection.Clockwise, true, false);
        }
        d.DrawGeometry(null, pen, g);
    }
}

/// <summary>A clock with hands.</summary>
public sealed class Dial : FrameworkElement
{
    private readonly Palette c;
    private TimeSpan time;
    private ClockStyle style;
    private Brush accent = Brushes.White;
    public Dial(Palette palette) { c = palette; FlowDirection = FlowDirection.LeftToRight; }
    public void Update(TimeSpan t, ClockStyle s, Brush b) { (time, style, accent) = (t, s, b); InvalidateVisual(); }

    protected override void OnRender(DrawingContext d)
    {
        var r = Math.Min(ActualWidth, ActualHeight) / 2;
        var o = new Point(ActualWidth / 2, ActualHeight / 2);
        Point At(double turn, double length) => new(o.X + length * Math.Sin(turn * 2 * Math.PI), o.Y - length * Math.Cos(turn * 2 * Math.PI));
        d.DrawEllipse(c.Raised, null, o, r, r);
        if (style == ClockStyle.Numbered)
            for (var n = 1; n <= 12; n++)
            {
                var big = n % 3 == 0;
                var t = new FormattedText(n.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, big ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), big ? 9.5 : 7.5, big ? c.Ink : c.Ink2, 1);
                var p = At(n / 12.0, r * 0.8);
                d.DrawText(t, new(p.X - t.Width / 2, p.Y - t.Height / 2));
            }
        else if (style == ClockStyle.Minimal) for (var n = 0; n < 4; n++) d.DrawEllipse(c.Ink2, null, At(n / 4.0, r * 0.82), 1.5, 1.5);
        else for (var n = 0; n < 60; n++) d.DrawLine(new Pen(n % 15 == 0 ? c.Ink : c.Ink2, n % 5 == 0 ? 1.4 : 0.6), At(n / 60.0, r * (n % 5 == 0 ? 0.8 : 0.88)), At(n / 60.0, r * 0.94));
        void Hand(double turn, double length, double width, Brush b) => d.DrawLine(new Pen(b, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, o, At(turn, length));
        Hand(time.TotalHours % 12 / 12, r * 0.5, 3, c.Ink);
        Hand(time.TotalMinutes % 60 / 60, r * 0.74, 2, c.Ink);
        if (style != ClockStyle.Minimal) Hand(time.Seconds / 60.0, r * 0.8, 1, accent);
        d.DrawEllipse(accent, null, o, 2.5, 2.5);
    }
}
