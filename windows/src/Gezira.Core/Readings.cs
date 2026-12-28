using System.Text.Json;

namespace Gezira.Core;

/// <summary>A verse with its meaning from التفسير الميسر, as QuranEnc.com publishes them.</summary>
public sealed record Verse(int Sura, int Aya, string Text, string Meaning)
{
    public string Reference => $"سورة {Suras[Sura - 1]}، آية {Aya}";
    public string Link => $"https://quranenc.com/ar/browse/arabic_moyassar/{Sura}";

    internal static readonly string[] Suras = [.. """
        الفاتحة البقرة آل_عمران النساء المائدة الأنعام الأعراف الأنفال التوبة يونس هود يوسف الرعد إبراهيم الحجر النحل الإسراء الكهف مريم طه الأنبياء الحج المؤمنون النور
        الفرقان الشعراء النمل القصص العنكبوت الروم لقمان السجدة الأحزاب سبأ فاطر يس الصافات ص الزمر غافر فصلت الشورى الزخرف الدخان الجاثية الأحقاف محمد الفتح الحجرات ق
        الذاريات الطور النجم القمر الرحمن الواقعة الحديد المجادلة الحشر الممتحنة الصف الجمعة المنافقون التغابن الطلاق التحريم الملك القلم الحاقة المعارج نوح الجن المزمل المدثر
        القيامة الإنسان المرسلات النبأ النازعات عبس التكوير الانفطار المطففين الانشقاق البروج الطارق الأعلى الغاشية الفجر البلد الشمس الليل الضحى الشرح التين العلق القدر البينة
        الزلزلة العاديات القارعة التكاثر العصر الهمزة الفيل قريش الماعون الكوثر الكافرون النصر المسد الإخلاص الفلق الناس
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Replace('_', ' '))];
}

/// <summary>A hadith with its explanation, as HadeethEnc.com publishes them. The title is the short form the source gives it.</summary>
public sealed record Hadith(int Id, string Title, string Text, string From, string Grade, string Explanation)
{
    public string Link => $"https://hadeethenc.com/ar/browse/hadith/{Id}";
}

public sealed record SetDhikr(string Text, int Times, int Hadith, bool IsQuran);

public enum DhikrSet { Morning, Evening, Prayer }

public static class DhikrSets
{
    public static string Id(this DhikrSet s) => s switch { DhikrSet.Morning => "morning", DhikrSet.Evening => "evening", _ => "prayer" };
    public static string Name(this DhikrSet s) => s switch { DhikrSet.Morning => "أذكار الصباح", DhikrSet.Evening => "أذكار المساء", _ => "أذكار بعد الصلاة" };

    /// <summary>What its progress is saved under: once a day, or once for each prayer.</summary>
    public static string Key(this DhikrSet s, DateTimeOffset now, PrayerDay day) =>
        s == DhikrSet.Prayer ? $"prayer.{(int)(LastPrayer(now, day)?.Prayer ?? Prayer.Isha)}" : s.Id();

    /// <summary>The adhkar of this moment: after a prayer for a while, else the morning's until Dhuhr or the evening's from Asr to Isha.</summary>
    public static DhikrSet? Due(DateTimeOffset now, PrayerDay day, Func<DhikrSet, bool> isDone)
    {
        if (LastPrayer(now, day) is { } p)
        {
            // Time to pray first; the Friday prayer takes longer.
            var start = p.IsFriday && p.Prayer == Prayer.Dhuhr ? 35 : 10;
            var since = (now - p.Date).TotalMinutes;
            if (since >= start && since < start + 35 && !isDone(DhikrSet.Prayer)) return DhikrSet.Prayer;
        }
        if (now >= day[Prayer.Fajr] && now < day[Prayer.Dhuhr] && !isDone(DhikrSet.Morning)) return DhikrSet.Morning;
        if (now >= day[Prayer.Asr] && now < day[Prayer.Isha] && !isDone(DhikrSet.Evening)) return DhikrSet.Evening;
        return null;
    }

    private static PrayerMoment? LastPrayer(DateTimeOffset now, PrayerDay day) => day.Moments.LastOrDefault(m => m.Prayer != Prayer.Sunrise && m.Date <= now);
}

/// <summary>`Fetched` is the day the texts were taken from the sources. `Daily` are the hadiths that take turns; `Ramadan` and `LastTen` replace them in that month.</summary>
public sealed record Readings(string TafsirVersion, string Fetched, Verse[] Verses, Hadith[] Hadiths, int[] Daily, int[] Ramadan, int[] LastTen,
    SetDhikr Iftar, Dictionary<string, SetDhikr[]> Sets)
{
    public static readonly Readings All = Load();

    private static Readings Load()
    {
        using var s = typeof(Readings).Assembly.GetManifestResourceStream("readings")!;
        var text = new StreamReader(s).ReadToEnd();
        const string open = "###\"\"\"", close = "\"\"\"###";
        var from = text.IndexOf(open, StringComparison.Ordinal) + open.Length;
        return JsonSerializer.Deserialize<Readings>(text[from..text.LastIndexOf(close, StringComparison.Ordinal)], JsonSerializerOptions.Web)!;
    }

    public SetDhikr[] this[DhikrSet s] => Sets.GetValueOrDefault(s.Id()) ?? [];
    public Hadith? Find(int id) => Array.Find(Hadiths, h => h.Id == id);
    public Verse VerseOn(DateTimeOffset date) => Verses[Number(date) % Verses.Length];

    /// <summary>The last ten nights start on the evening of the 20th.</summary>
    public Hadith HadithOn(DateTimeOffset date, int? ramadanDay = null) => Find(ramadanDay switch
    {
        null => Daily[Number(date) % Daily.Length],
        < 20 and { } d => Ramadan[(d - 1) % Ramadan.Length],
        { } d => LastTen[(d - 20) % LastTen.Length],
    })!;

    private static int Number(DateTimeOffset date) => Math.Max(0, (date.LocalDateTime.Date - new DateTime(2026, 1, 1)).Days);
}
