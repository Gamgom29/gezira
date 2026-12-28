using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Gezira.Core;

public static class LinkCleaner
{
    private static readonly HashSet<string> Exact = ["fbclid", "gclid", "gbraid", "wbraid", "dclid", "msclkid", "ttclid", "twclid", "yclid",
        "igshid", "igsh", "mc_cid", "mc_eid", "_hsenc", "_hsmi", "mkt_tok", "vero_id", "oly_anon_id", "oly_enc_id", "ref_src", "ref_url", "srsltid"];
    /// <summary>Names that are tracking only on these sites; elsewhere they can be real parameters.</summary>
    private static readonly Dictionary<string, string[]> PerSite = new()
    {
        ["youtube.com"] = ["si", "pp", "feature"], ["youtu.be"] = ["si", "feature"], ["open.spotify.com"] = ["si", "context"],
        ["x.com"] = ["s", "t"], ["twitter.com"] = ["s", "t"], ["tiktok.com"] = ["_t", "_r", "is_from_webapp", "sender_device"],
        ["facebook.com"] = ["mibextid", "__tn__", "__cft__[0]"],
    };

    /// <summary>The cleaned link, or null when the text is not a single web link or has nothing to remove.</summary>
    public static string? Clean(string text)
    {
        var t = text.Trim();
        if (t.Any(char.IsWhiteSpace) || !Uri.TryCreate(t, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) return null;
        // Worked on as text, so that everything kept stays exactly as it was written.
        var hash = t.IndexOf('#');
        var fragment = hash < 0 ? "" : t[hash..];
        var rest = hash < 0 ? t : t[..hash];
        var q = rest.IndexOf('?');
        if (q < 0 || q == rest.Length - 1) return null;
        var host = u.Host.ToLowerInvariant();
        var site = PerSite.FirstOrDefault(p => host == p.Key || host.EndsWith("." + p.Key, StringComparison.Ordinal)).Value ?? [];
        var items = rest[(q + 1)..].Split('&');
        var kept = items.Where(i =>
        {
            var n = Uri.UnescapeDataString(i.Split('=')[0]).ToLowerInvariant();
            return !n.StartsWith("utm_", StringComparison.Ordinal) && !Exact.Contains(n) && !site.Contains(n);
        }).ToArray();
        return kept.Length == items.Length ? null : rest[..q] + (kept.Length > 0 ? "?" + string.Join('&', kept) : "") + fragment;
    }
}

public sealed record LyricLine(double Time, string Text);

public static class Lyrics
{
    public static List<LyricLine> Parse(string lrc)
    {
        var o = new List<LyricLine>();
        foreach (var line in lrc.Split('\n', '\r'))
        {
            var rest = line;
            var times = new List<double>();
            while (rest.StartsWith('[') && rest.IndexOf(']') is > 0 and var close)
            {
                var p = rest[1..close].Split(':');
                if (p.Length == 2 && double.TryParse(p[0], CultureInfo.InvariantCulture, out var m) && double.TryParse(p[1], CultureInfo.InvariantCulture, out var s)) times.Add(m * 60 + s);
                rest = rest[(close + 1)..];
            }
            if (rest.Trim() is { Length: > 0 } text) o.AddRange(times.Select(t => new LyricLine(t, text)));
        }
        return [.. o.OrderBy(l => l.Time)];
    }

    /// <summary>The line being sung, or -1 before the first.</summary>
    public static int Index(IReadOnlyList<LyricLine> lines, double t)
    {
        for (var i = lines.Count - 1; i >= 0; i--) if (lines[i].Time <= t) return i;
        return -1;
    }
}

public static class ArabicText
{
    private static readonly string[] Hours = ["اتناشر", "واحدة", "اتنين", "تلاتة", "أربعة", "خمسة", "ستة", "سبعة", "تمانية", "تسعة", "عشرة", "حداشر"];
    private static readonly string[] Past = ["", "وخمسة", "وعشرة", "وربع", "وتلت", "ونص إلا خمسة", "ونص", "ونص وخمسة", "إلا تلت", "إلا ربع", "إلا عشرة", "إلا خمسة"];
    private static readonly string[] MonthNames = ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
    private static readonly string[] DayNames = ["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"];

    public static string Month(DateTime d) => MonthNames[d.Month - 1];
    public static string Weekday(DateTime d) => DayNames[(int)d.DayOfWeek];
    public static string DayMonth(DateTime d) => $"{d.Day} {Month(d)}";

    /// <summary>The time as it is said in Egypt, to the nearest five minutes: "الساعة تسعة إلا ربع".</summary>
    public static string SpokenTime(int hour, int minute)
    {
        var total = (hour * 60 + minute + 2) / 5;
        var step = total % 12;
        return $"الساعة {Hours[(total / 12 + (step >= 8 ? 1 : 0)) % 12]} {Past[step]}".Trim();
    }

    public static string Duration(int m) => m < 60 ? $"{m}د" : m % 60 == 0 ? $"{m / 60}س" : $"{m / 60}س {m % 60}د";

    public static string Days(int n) => n switch { 1 => "يوم", 2 => "يومين", >= 3 and <= 10 => $"{n} أيام", _ => $"{n} يوم" };

    /// <summary>12-hour clock from minutes after midnight.</summary>
    public static string Clock(int minutes, bool suffix = true)
    {
        var h = minutes / 60 % 24;
        return $"{(h % 12 == 0 ? 12 : h % 12)}:{minutes % 60:00}" + (suffix ? h < 12 ? " ص" : " م" : "");
    }

    public static string? TimeRange(TaskItem t) => t is { Start: { } s, End: { } e }
        // Isolated left-to-right, so the start stays before the end.
        ? $"\u200E{Clock(s, false)}–{Clock(e, false)}\u200E" + (e % 1440 / 60 < 12 ? " ص" : " م") : null;
}

public sealed record YouTubeVideo(string Id, string Title, string Channel, DateTimeOffset Published)
{
    public string Thumbnail => $"https://i.ytimg.com/vi/{Id}/mqdefault.jpg";
    public string Watch => $"https://www.youtube.com/watch?v={Id}";
}

public sealed record YouTubeChannel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Feed() => $"https://www.youtube.com/feeds/videos.xml?channel_id={Id}";

    public static List<YouTubeChannel> Defaults() =>
    [
        new() { Id = "UCmMcOjsVehVlEOteyrhjI2Q", Name = "Alafasy", Topic = "قرآن" },
        new() { Id = "UClhJaB9R-6zSaUs60K3FPCA", Name = "عبد الباسط عبد الصمد", Topic = "قرآن" },
        new() { Id = "UCwjLh640nGXSGa9iHRS31ag", Name = "إذاعة ثمانية", Topic = "بودكاست" },
        new() { Id = "UCEg4_mU2CqqtQxWwzL_uh-w", Name = "AJ+ ساحة", Topic = "معرفة" },
        new() { Id = "UCEHvaZ336u7TIsUQ2c6SAeQ", Name = "دروس أونلاين", Topic = "تعلّم" },
    ];
}

public static partial class YouTube
{
    [GeneratedRegex(@"youtube\.com/channel/(UC[\w-]{22})")] private static partial Regex ChannelLink();
    [GeneratedRegex(@"^[\w-]{11}$")] private static partial Regex VideoId();

    /// <summary>Where typing in the search box should go: a YouTube link opens as is, anything else is a search.</summary>
    public static Uri? Destination(string input)
    {
        var t = input.Trim();
        if (t.Length == 0) return null;
        var candidate = t.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? t : "https://" + t;
        if (!t.Contains(' ') && Uri.TryCreate(candidate, UriKind.Absolute, out var u) && IsYouTube(u))
            return u.Host == "youtu.be" ? new Uri("https://www.youtube.com/watch?v=" + u.AbsolutePath.Trim('/')) : u;
        return new Uri("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(t));
    }

    public static bool IsYouTube(Uri u)
    {
        if (u.Scheme is not ("http" or "https")) return false;
        var h = u.Host.ToLowerInvariant();
        return h is "youtu.be" or "youtube.com" || h.EndsWith(".youtube.com", StringComparison.Ordinal);
    }

    public static string? ChannelId(string page) => ChannelLink().Match(page) is { Success: true } m ? m.Groups[1].Value : null;

    public static List<YouTubeVideo> ParseFeed(string xml)
    {
        try
        {
            using var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            string? Text(XElement e, string name) => e.Descendants().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim();
            return [.. XDocument.Load(r).Descendants().Where(e => e.Name.LocalName == "entry")
                .Select(e => new YouTubeVideo(Text(e, "videoId") ?? "", Text(e, "title") ?? "", Text(e, "name") ?? "",
                    DateTimeOffset.TryParse(Text(e, "published"), CultureInfo.InvariantCulture, out var d) ? d : default))
                .Where(v => VideoId().IsMatch(v.Id))];
        }
        catch (XmlException) { return []; }
    }
}
