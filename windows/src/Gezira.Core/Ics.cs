using System.Globalization;
using System.Text.RegularExpressions;

namespace Gezira.Core;

/// <summary>One event of a calendar. `Link` is the video call, when there is one.</summary>
public sealed record CalendarEvent(string Id, string Title, DateTimeOffset Start, DateTimeOffset End, bool IsAllDay, string? Link);

/// <summary>Reads iCalendar files, the format Google, Outlook and Apple all share a calendar in.
/// Repeating events are followed for the usual rules; ones it does not know show only their first time.</summary>
public static partial class Ics
{
    private sealed record Line(string Name, Dictionary<string, string> Args, string Value);

    [GeneratedRegex(@"https://[^\s<>""\\]+")] private static partial Regex Links();
    private static readonly string[] CallHosts = ["zoom.us", "meet.google.com", "teams.microsoft.com", "teams.live.com", "webex.com", "facetime.apple.com"];

    /// <summary>The events that touch the time between `from` and `to`, all-day ones first.</summary>
    public static List<CalendarEvent> Read(string text, DateTimeOffset from, DateTimeOffset to)
    {
        var found = new List<CalendarEvent>();
        // Single times of a repeating event that were moved or changed on their own.
        var moved = new HashSet<(string, DateTimeOffset)>();
        var blocks = Blocks(text);
        foreach (var b in blocks)
            if (Get(b, "RECURRENCE-ID") is { } r && Time(r) is { } t) moved.Add((Get(b, "UID")?.Value ?? "", t.Start));
        foreach (var b in blocks)
        {
            if (Get(b, "DTSTART") is not { } s || Time(s) is not { } start || Get(b, "STATUS")?.Value == "CANCELLED") continue;
            var uid = Get(b, "UID")?.Value ?? "";
            var length = Get(b, "DTEND") is { } e && Time(e) is { } end ? end.Start - start.Start
                : Get(b, "DURATION") is { } d ? Duration(d.Value) : start.IsDay ? TimeSpan.FromDays(1) : TimeSpan.Zero;
            var title = Unescape(Get(b, "SUMMARY")?.Value ?? "");
            var link = CallLink(string.Join(' ', new[] { "X-GOOGLE-CONFERENCE", "URL", "LOCATION", "DESCRIPTION" }.Select(n => Unescape(Get(b, n)?.Value ?? ""))));
            var except = b.Where(l => l.Name == "EXDATE")
                .SelectMany(l => l.Value.Split(',').Select(v => Time(l with { Value = v })?.Start)).OfType<DateTimeOffset>().ToHashSet();
            var isMoved = Get(b, "RECURRENCE-ID") is not null;
            var times = Get(b, "RRULE") is { } rule && !isMoved ? Repeat(start, rule.Value, to) : [start.Start];
            foreach (var t in times)
            {
                if (t >= to) break;
                var finish = t + length;
                if (finish <= from && !(length == TimeSpan.Zero && t >= from) || except.Contains(t) || !isMoved && moved.Contains((uid, t))) continue;
                found.Add(new($"{uid}{t.ToUnixTimeSeconds()}", title.Length > 0 ? title : "من غير اسم", t, finish, start.IsDay, link));
            }
        }
        return [.. found.OrderBy(e => !e.IsAllDay).ThenBy(e => e.Start)];
    }

    public static bool IsCalendar(string text) => text.AsSpan().TrimStart("\uFEFF \r\n\t").StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase);

    public static string? CallLink(string text) => Links().Matches(text).Select(m => m.Value.TrimEnd('.', ',', ')', '>'))
        .FirstOrDefault(l => Uri.TryCreate(l, UriKind.Absolute, out var u) && CallHosts.Any(h => u.Host == h || u.Host.EndsWith("." + h, StringComparison.Ordinal)));

    private static List<List<Line>> Blocks(string text)
    {
        // A long line goes on in the next one, which then starts with a space.
        var lines = text.Replace("\r\n", "\n").Replace("\n ", "").Replace("\n\t", "").Split('\n');
        var all = new List<List<Line>>();
        List<Line>? now = null;
        var inside = 0;
        foreach (var l in lines)
        {
            if (l == "BEGIN:VEVENT") { now = []; inside = 0; continue; }
            if (now is null) continue;
            if (l == "END:VEVENT") { all.Add(now); now = null; continue; }
            // An alarm inside the event has fields of the same names.
            if (l.StartsWith("BEGIN:", StringComparison.Ordinal)) { inside++; continue; }
            if (l.StartsWith("END:", StringComparison.Ordinal)) { inside--; continue; }
            if (inside > 0) continue;
            var quoted = false;
            var colon = -1;
            for (var i = 0; i < l.Length && colon < 0; i++) { if (l[i] == '"') quoted = !quoted; else if (l[i] == ':' && !quoted) colon = i; }
            if (colon < 0) continue;
            var head = l[..colon].Split(';');
            var args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in head.Skip(1)) if (a.Split('=', 2) is [var k, var v]) args[k] = v.Trim('"');
            now.Add(new(head[0].ToUpperInvariant(), args, l[(colon + 1)..].TrimEnd('\r')));
        }
        return all;
    }

    private static Line? Get(List<Line> b, string name) => b.Find(l => l.Name == name);

    private readonly record struct Moment(DateTime Local, TimeZoneInfo Zone, bool IsDay)
    {
        public DateTimeOffset Start => At(Local);
        public DateTimeOffset At(DateTime local)
        {
            // A clock change can skip this hour.
            if (Zone.IsInvalidTime(local)) local = local.AddHours(1);
            return new(local, Zone.GetUtcOffset(local));
        }
    }

    private static Moment? Time(Line l)
    {
        var v = l.Value.Trim();
        if (DateTime.TryParseExact(v, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return new(day, TimeZoneInfo.Local, true);
        var utc = v.EndsWith('Z');
        if (!DateTime.TryParseExact(v.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return null;
        var zone = utc ? TimeZoneInfo.Utc : l.Args.TryGetValue("TZID", out var id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var z) ? z : TimeZoneInfo.Local;
        return new(t, zone, false);
    }

    private static TimeSpan Duration(string v)
    {
        try { return v.EndsWith('W') && int.TryParse(v.AsSpan(1, v.Length - 2), out var w) ? TimeSpan.FromDays(7 * w) : System.Xml.XmlConvert.ToTimeSpan(v); }
        catch (FormatException) { return TimeSpan.Zero; }
    }

    private static readonly string[] Weekdays = ["SU", "MO", "TU", "WE", "TH", "FR", "SA"];

    private static IEnumerable<DateTimeOffset> Repeat(Moment start, string rule, DateTimeOffset to)
    {
        var r = rule.Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0].ToUpperInvariant(), p => p[1].ToUpperInvariant());
        var every = r.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out var n) && n > 0 ? n : 1;
        var count = r.TryGetValue("COUNT", out var cv) && int.TryParse(cv, out var c) ? c : int.MaxValue;
        var until = DateTimeOffset.MaxValue;
        if (r.TryGetValue("UNTIL", out var uv) && Time(new("UNTIL", [], uv)) is { } u) until = u.IsDay ? u.At(u.Local.AddDays(1)).AddTicks(-1) : u.Start;
        var days = r.TryGetValue("BYDAY", out var bv) ? bv.Split(',') : [];
        var monthDays = r.TryGetValue("BYMONTHDAY", out var mv) ? mv.Split(',').Select(x => int.TryParse(x, out var q) ? q : 0).Where(q => q != 0).ToArray() : [];
        var first = start.Local;
        var unknown = r.Keys.Except(["FREQ", "INTERVAL", "COUNT", "UNTIL", "BYDAY", "BYMONTHDAY", "WKST", "BYMONTH"]).Any();
        if (unknown || r.ContainsKey("BYMONTH") && r.GetValueOrDefault("FREQ") != "YEARLY" || r.GetValueOrDefault("FREQ") == "YEARLY" && days.Length > 0) { yield return start.Start; yield break; }

        var given = 0;
        for (var step = 0; step < 20000; step++)
        {
            IEnumerable<DateTime> period;
            switch (r.GetValueOrDefault("FREQ"))
            {
                case "DAILY":
                    var d = first.AddDays(step * every);
                    period = days.Length == 0 || days.Contains(Weekdays[(int)d.DayOfWeek]) ? [d] : [];
                    break;
                case "WEEKLY":
                    // Weeks count from Monday unless the rule says otherwise.
                    var begin = r.GetValueOrDefault("WKST") == "SU" ? 0 : 1;
                    var week = first.AddDays(-(((int)first.DayOfWeek - begin + 7) % 7) + step * 7 * every);
                    period = days.Length == 0 ? [first.AddDays(step * 7 * every)] : Enumerable.Range(0, 7).Select(i => week.AddDays(i)).Where(x => days.Contains(Weekdays[(int)x.DayOfWeek]));
                    break;
                case "MONTHLY":
                    var month = new DateTime(first.Year, first.Month, 1).AddMonths(step * every);
                    period = InMonth(month, first, days, monthDays);
                    break;
                case "YEARLY":
                    var y = first.Year + step * every;
                    period = y <= 9998 && first.Day <= DateTime.DaysInMonth(y, first.Month) ? [new DateTime(y, first.Month, first.Day) + first.TimeOfDay] : [];
                    if (y > 9998) yield break;
                    break;
                default: yield return start.Start; yield break;
            }
            foreach (var x in period.Where(x => x >= first).Order())
            {
                var at = start.At(x);
                if (at > until || at >= to || given++ >= count) yield break;
                yield return at;
            }
        }
    }

    private static IEnumerable<DateTime> InMonth(DateTime month, DateTime first, string[] days, int[] monthDays)
    {
        var size = DateTime.DaysInMonth(month.Year, month.Month);
        if (monthDays.Length == 0 && days.Length == 0) monthDays = [first.Day];
        var all = Enumerable.Range(1, size).Where(d => monthDays.Length == 0 || monthDays.Contains(d) || monthDays.Contains(d - size - 1));
        if (days.Length > 0) all = all.Where(d => days.Any(rule =>
        {
            // "2TU" is the second Tuesday, "-1FR" the last Friday.
            var name = Weekdays[(int)month.AddDays(d - 1).DayOfWeek];
            if (!rule.EndsWith(name, StringComparison.Ordinal)) return false;
            return !int.TryParse(rule[..^2], out var nth) || (nth > 0 ? (d - 1) / 7 + 1 == nth : (size - d) / 7 + 1 == -nth);
        }));
        return all.Select(d => month.AddDays(d - 1) + first.TimeOfDay);
    }

    private static string Unescape(string s) => s.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim();
}
