namespace Gezira.Core;

public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb Hex(uint h) => new((h >> 16 & 255) / 255.0, (h >> 8 & 255) / 255.0, (h & 255) / 255.0);
    public Rgb Mix(Rgb o, double t) => new(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t);

    /// <summary>WCAG contrast.</summary>
    public double Contrast(Rgb o)
    {
        double a = Luminance, b = o.Luminance;
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
    private double Luminance
    {
        get
        {
            static double F(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return 0.2126 * F(R) + 0.7152 * F(G) + 0.0722 * F(B);
        }
    }
}

/// <summary>The colours of the sky at a moment, following the city's real prayer times.</summary>
public sealed record SkyColors
{
    /// <summary>From the top of the sky down to the horizon.</summary>
    public Rgb Top { get; }
    public Rgb Middle { get; }
    public Rgb Low { get; }
    public Rgb Sun { get; }
    /// <summary>0 by day, 1 at night.</summary>
    public double Stars { get; }
    public Rgb Ground => Top.Mix(default, 0.55);

    private static readonly uint[] Night = [0x060920, 0x10163A, 0x2A2C62, 0xCFC6FF];

    public SkyColors(DateTimeOffset now, PrayerSchedule schedule)
    {
        var d = schedule.Today;
        // Date, colours (top, middle, low, sun), stars.
        (DateTimeOffset At, uint[] C, double Stars)[] keys =
        [
            (d[Prayer.Fajr].AddMinutes(-45), Night, 1),
            (d[Prayer.Fajr], [0x0B1233, 0x26356F, 0x6F679F, 0xB9C2FF], 0.8),
            (d[Prayer.Sunrise], [0x143765, 0x4A6D9F, 0xC98662, 0xFFD9A0], 0),
            (d[Prayer.Dhuhr], [0x0B3F7F, 0x1C65AD, 0x3D86C4, 0xFFE28A], 0),
            (d[Prayer.Asr], [0x114275, 0x3578A8, 0x6F95AB, 0xFFCF6E], 0),
            (d[Prayer.Maghrib].AddMinutes(-60), [0x1A3566, 0x4F6D95, 0xC08A5C, 0xFFB866], 0),
            (d[Prayer.Maghrib], [0x1C1F52, 0x8C3F69, 0xDD7440, 0xFFA25E], 0.15),
            (d[Prayer.Isha], [0x0A0C2B, 0x29215A, 0x5F3F86, 0xCBBCFF], 0.9),
            (d[Prayer.Isha].AddMinutes(90), Night, 1),
        ];
        var i = Array.FindLastIndex(keys, k => k.At <= now);
        var from = keys[Math.Max(0, i)];
        var to = i < 0 ? keys[0] : keys[Math.Min(i + 1, keys.Length - 1)];
        var t = to.At > from.At ? Math.Clamp((now - from.At) / (to.At - from.At), 0, 1) : 0;
        Rgb C(int n) => Rgb.Hex(from.C[n]).Mix(Rgb.Hex(to.C[n]), t);
        Top = C(0); Middle = C(1); Low = C(2); Sun = C(3);
        Stars = from.Stars + (to.Stars - from.Stars) * t;
    }
}

/// <summary>The day laid out on the horizon, right to left like the text. Minutes count from midnight.</summary>
public sealed record DayAxis
{
    public double Start { get; }
    public double End { get; }
    public double Width { get; }
    public double Margin { get; }

    /// <summary>Covers at least a little before Fajr until 11 pm, and everything in `including`.</summary>
    public DayAxis(IReadOnlyCollection<int> prayers, IReadOnlyCollection<int> including, double width, double margin = 36)
    {
        Start = Math.Max(0, Math.Min((prayers.Count > 0 ? prayers.Min() : 300) - 28, including.Count > 0 ? including.Min() : 1440));
        End = Math.Min(1440, Math.Max(1380, prayers.Concat(including).DefaultIfEmpty(0).Max()));
        Width = width;
        Margin = margin;
    }

    public double X(double minute) => Width - Margin - (Math.Clamp(minute, Start, End) - Start) / (End - Start) * (Width - 2 * Margin);
    public double Minute(double x) => Start + Math.Clamp((Width - Margin - x) / (Width - 2 * Margin), 0, 1) * (End - Start);

    /// <summary>Puts blocks that overlap on separate rows. Null means no row had room.</summary>
    public static int?[] Rows(IEnumerable<(double Low, double High)> spans, int count, double gap = 4)
    {
        var taken = Enumerable.Range(0, count).Select(_ => new List<(double Low, double High)>()).ToArray();
        return spans.Select(s =>
        {
            var i = Array.FindIndex(taken, row => row.All(o => o.High < s.Low - gap || o.Low > s.High + gap));
            if (i < 0) return (int?)null;
            taken[i].Add(s);
            return i;
        }).ToArray();
    }
}
