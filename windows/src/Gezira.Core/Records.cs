using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gezira.Core;

/// <summary>A civil day as "yyyy-MM-dd", so records do not shift when the time zone changes.</summary>
public static class DayKey
{
    public static string Of(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Of(DateTimeOffset d) => Of(d.LocalDateTime);
    /// <summary>Noon of the day.</summary>
    public static DateTime? Date(string key) =>
        DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.AddHours(12) : null;
    /// <summary>The last `count` days, oldest first, ending with `date`.</summary>
    public static string[] Last(int count, DateTimeOffset date) => [.. Enumerable.Range(0, count).Select(i => Of(date.LocalDateTime.Date.AddDays(i - count + 1)))];
}

public sealed record TaskItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Day { get; set; } = "";
    /// <summary>Minutes after midnight. An end before the start means it runs past midnight.</summary>
    public int? Start { get; set; }
    public int? End { get; set; }
    public bool IsDone { get; set; }

    public TaskItem() { }
    public TaskItem(string title, string day, int? start = null, int? end = null, bool isDone = false)
    {
        Title = title; Day = day; Start = start; End = end; IsDone = isDone;
    }

    public bool IsActive(string today, int minute)
    {
        if (IsDone || Start is not { } s || End is not { } e) return false;
        if (e > s) return Day == today && minute >= s && minute < e;
        if (Day == today) return minute >= s;
        return DayKey.Date(Day) is { } d && DayKey.Of(d.AddDays(1)) == today && minute < e;
    }
}

public sealed record Habit
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Symbol { get; set; } = "star.fill";
    public uint Color { get; set; }
    public int Target { get; set; } = 1;
    public Habit() { }
    public Habit(string name, string symbol, uint color, int target) { Name = name; Symbol = symbol; Color = color; Target = Math.Max(1, target); }
    [JsonIgnore] public string Key => Id.ToString().ToUpperInvariant();
}

public sealed record Dhikr
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public int Count { get; set; } = 1;
    public bool IsEnabled { get; set; } = true;
    public Dhikr() { }
    public Dhikr(string text, int count, bool isEnabled) { Text = text; Count = count; IsEnabled = isEnabled; }

    public static List<Dhikr> Defaults() =>
    [
        new("سبحان الله", 33, true), new("الحمد لله", 33, true), new("الله أكبر", 34, true),
        new("لا إله إلا الله", 10, false), new("اللهم صلِّ على سيدنا محمد", 10, false),
        new("لا حول ولا قوة إلا بالله", 10, false), new("أستغفر الله", 10, false),
    ];
}

public sealed record ExtraWorship(string Id, string Name);

public sealed record FocusDay
{
    public int Minutes { get; set; }
    public int Sessions { get; set; }
}

/// <summary>The confirmed sunnah prayers around each obligatory prayer: 12 rak'as a day.</summary>
public sealed record Sunnah(string Id, Prayer Prayer, int Rakaas, string Name)
{
    public static readonly Sunnah[] All =
    [
        new("sunnah.fajr", Prayer.Fajr, 2, "ركعتين قبل الفجر"),
        new("sunnah.dhuhr.before", Prayer.Dhuhr, 4, "أربع ركعات قبل الظهر"),
        new("sunnah.dhuhr.after", Prayer.Dhuhr, 2, "ركعتين بعد الظهر"),
        new("sunnah.maghrib", Prayer.Maghrib, 2, "ركعتين بعد المغرب"),
        new("sunnah.isha", Prayer.Isha, 2, "ركعتين بعد العشاء"),
    ];
}

/// <summary>Everything the user records. Saved as one JSON file.</summary>
public sealed class Records
{
    public const string Duha = "duha";

    public List<TaskItem> Tasks { get; set; } = [];
    public List<Habit> Habits { get; set; } =
    [
        new("اشرب مية", "drop.fill", 0x3E8BFF, 8), new("رياضة", "figure.run", 0xF2A33A, 1), new("قراية", "book.fill", 0xB56CFF, 1),
    ];
    public Dictionary<string, Dictionary<string, int>> HabitLog { get; set; } = [];
    public Dictionary<string, HashSet<string>> WorshipLog { get; set; } = [];
    public List<ExtraWorship> Extras { get; set; } = [new("wird", "ورد قرآن"), new("morning", "أذكار الصباح"), new("evening", "أذكار المساء")];
    public List<Dhikr> Adhkar { get; set; } = Dhikr.Defaults();
    public Dictionary<string, int> TasbeehLog { get; set; } = [];
    /// <summary>How often each dhikr of a set was said on `DhikrDay`. Only the last day is kept.</summary>
    public string DhikrDay { get; set; } = "";
    public Dictionary<string, int[]> DhikrCounts { get; set; } = [];
    public Dictionary<string, FocusDay> FocusLog { get; set; } = [];
    /// <summary>Best result per game.</summary>
    public Dictionary<string, int> GameBest { get; set; } = [];

    // Tasks

    /// <summary>The day's list plus unfinished ones carried over from earlier days, timed ones first.</summary>
    public List<TaskItem> TasksFor(string day) =>
        [.. Tasks.Where(t => t.Day == day || string.CompareOrdinal(t.Day, day) < 0 && !t.IsDone).OrderBy(t => t.IsDone).ThenBy(t => t.Start ?? 9999)];

    public double TaskProgress(string day)
    {
        var list = Tasks.Where(t => t.Day == day).ToList();
        return list.Count == 0 ? 0 : (double)list.Count(t => t.IsDone) / list.Count;
    }

    // Habits

    public int HabitCount(Habit h, string day) => HabitLog.GetValueOrDefault(day)?.GetValueOrDefault(h.Key) ?? 0;
    public double HabitProgress(Habit h, string day) => Math.Min(1, (double)HabitCount(h, day) / h.Target);

    /// <summary>Adds one; a tap on a finished habit starts it over.</summary>
    public void TapHabit(Habit h, string day)
    {
        var n = HabitCount(h, day);
        if (!HabitLog.TryGetValue(day, out var log)) HabitLog[day] = log = [];
        log[h.Key] = n >= h.Target ? 0 : n + 1;
    }

    /// <summary>Consecutive finished days. Today only counts once finished, and does not break the streak before that.</summary>
    public int HabitStreak(Habit h, DateTimeOffset today) => Streak(today, d => HabitProgress(h, d) >= 1);

    // Worship

    public bool IsDone(string id, string day) => WorshipLog.GetValueOrDefault(day)?.Contains(id) ?? false;

    public void ToggleWorship(string id, string day)
    {
        if (!WorshipLog.TryGetValue(day, out var set)) WorshipLog[day] = set = [];
        if (!set.Remove(id)) set.Add(id);
        if (set.Count == 0) WorshipLog.Remove(day);
    }

    public int PrayersDone(string day) => PrayerInfo.Obligatory.Count(p => IsDone(p.RecordId(), day));
    public int ExtrasDone(string day) => WorshipLog.GetValueOrDefault(day)?.Count(i => !i.StartsWith("prayer.", StringComparison.Ordinal)) ?? 0;
    public int SunnahRakaas(string day) => Sunnah.All.Where(s => IsDone(s.Id, day)).Sum(s => s.Rakaas);
    public double WorshipProgress(string day) => PrayersDone(day) / 5.0;
    public int PrayerStreak(DateTimeOffset today) => Streak(today, d => PrayersDone(d) == 5);

    // Adhkar of the day

    public int DhikrCount(string key, int index, string day) =>
        DhikrDay == day && DhikrCounts.TryGetValue(key, out var c) && index >= 0 && index < c.Length ? c[index] : 0;

    /// <summary>The first dhikr of the set still to be said; null when it is finished.</summary>
    public int? NextDhikr(string key, SetDhikr[] set, string day)
    {
        for (var i = 0; i < set.Length; i++) if (DhikrCount(key, i, day) < set[i].Times) return i;
        return null;
    }

    public void SayDhikr(string key, int index, SetDhikr[] set, string day)
    {
        if (index < 0 || index >= set.Length || DhikrCount(key, index, day) >= set[index].Times) return;
        if (DhikrDay != day) { DhikrDay = day; DhikrCounts = []; }
        var c = DhikrCounts.GetValueOrDefault(key) ?? [];
        if (c.Length < set.Length) Array.Resize(ref c, set.Length);
        c[index]++;
        DhikrCounts[key] = c;
    }
    public void RestartDhikr(string key) => DhikrCounts.Remove(key);

    private static int Streak(DateTimeOffset today, Func<string, bool> done)
    {
        var d = today.LocalDateTime.Date;
        var n = done(DayKey.Of(d)) ? 1 : 0;
        while (done(DayKey.Of(d = d.AddDays(-1)))) n++;
        return n;
    }

    /// <summary>First day with any record, for "since the beginning".</summary>
    [JsonIgnore]
    public string? FirstDay => WorshipLog.Keys.Concat(HabitLog.Keys).Concat(FocusLog.Keys).Concat(Tasks.Select(t => t.Day)).Min(StringComparer.Ordinal);
}

public static class Json
{
    /// <summary>Names as the Mac app writes them. A field missing from an older file keeps its default.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}
