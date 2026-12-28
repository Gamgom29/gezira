using System.Globalization;

namespace Gezira.Core;

public enum Prayer { Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha }

public static class PrayerInfo
{
    public static readonly Prayer[] Obligatory = [Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha];

    public static string Name(this Prayer p) => p switch
    {
        Prayer.Fajr => "الفجر", Prayer.Sunrise => "الشروق", Prayer.Dhuhr => "الظهر",
        Prayer.Asr => "العصر", Prayer.Maghrib => "المغرب", _ => "العشاء",
    };
    public static string RecordId(this Prayer p) => $"prayer.{(int)p}";
}

public sealed record PrayerMoment(Prayer Prayer, DateTimeOffset Date, bool IsFriday)
{
    public string Name => Prayer == Prayer.Dhuhr && IsFriday ? "الجمعة" : Prayer.Name();
}

/// <summary>A date in the Umm al-Qura calendar, moved by the days the local sighting of the moon differs from it.</summary>
public readonly record struct HijriDay(int Year, int Month, int Day)
{
    private static readonly UmAlQuraCalendar Calendar = new();
    private static readonly string[] Months = ["محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة", "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة"];

    public bool IsRamadan => Month == 9;
    public string MonthName => Months[Month - 1];

    /// <summary>With a shift of 1 every month starts a day later.</summary>
    public static HijriDay Of(DateTime local, int shift = 0)
    {
        var d = local.Date.AddDays(-shift);
        return new(Calendar.GetYear(d), Calendar.GetMonth(d), Calendar.GetDayOfMonth(d));
    }
    public static HijriDay Of(DateTimeOffset date, TimeZoneInfo zone, int shift = 0) => Of(TimeZoneInfo.ConvertTime(date, zone).DateTime, shift);
}

/// <summary>Prayer times for one civil day in a city, from the sun's position. Works offline.</summary>
public sealed class PrayerDay
{
    public IReadOnlyList<PrayerMoment> Moments { get; }
    public HijriDay Hijri { get; }
    public DateTimeOffset this[Prayer p] => Moments[(int)p].Date;

    public PrayerDay(DateTimeOffset date, City city, int hijriShift = 0)
    {
        Hijri = HijriDay.Of(date, city.TimeZone, hijriShift);
        var local = TimeZoneInfo.ConvertTime(date, city.TimeZone);
        var midnightUtc = new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, TimeSpan.Zero);

        // Sun position at local solar noon.
        var d = midnightUtc.ToUnixTimeSeconds() / 86400.0 + 2440587.5 + 0.5 - city.Longitude / 360 - 2451545;
        var g = Rad(357.529 + 0.98560028 * d);
        var q = 280.459 + 0.98564736 * d;
        var l = Rad(q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g));
        var e = Rad(23.439 - 0.00000036 * d);
        var ascension = Deg(Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)));
        var declination = Math.Asin(Math.Sin(e) * Math.Sin(l));
        var equation = Math.IEEERemainder(q - ascension, 360) / 15;
        var lat = Rad(city.Latitude);

        // Hours between solar noon and the sun reaching `altitude` degrees.
        double Hours(double altitude)
        {
            var c = (Math.Sin(Rad(altitude)) - Math.Sin(lat) * Math.Sin(declination)) / (Math.Cos(lat) * Math.Cos(declination));
            return Deg(Math.Acos(Math.Clamp(c, -1, 1))) / 15;
        }

        var noon = 12 - city.Longitude / 15 - equation;
        var asrAltitude = Deg(Math.Atan(1 / (1 + Math.Tan(Math.Abs(lat - declination)))));
        var maghrib = noon + Hours(-0.833);
        var m = city.Method;
        var isha = m.IshaAngle is { } angle ? noon + Hours(-angle) : maghrib + (Hijri.IsRamadan ? m.IshaMinutesRamadan : m.IshaMinutes) / 60.0;

        double[] hours = [noon - Hours(-m.FajrAngle), noon - Hours(-0.833), noon, noon + Hours(asrAltitude), maghrib, isha];
        var friday = local.DayOfWeek == DayOfWeek.Friday;
        Moments = hours.Select((h, i) => new PrayerMoment((Prayer)i, midnightUtc.AddMinutes(Math.Round(h * 60, MidpointRounding.AwayFromZero)), friday)).ToArray();
    }

    private static double Rad(double d) => d * Math.PI / 180;
    private static double Deg(double r) => r * 180 / Math.PI;
}

public sealed class PrayerSchedule
{
    public PrayerDay Today { get; }
    public PrayerDay Tomorrow { get; }

    public PrayerSchedule(DateTimeOffset now, City city, int hijriShift = 0)
    {
        Today = new(now, city, hijriShift);
        // From the city's noon, so that a clock change cannot skip or repeat a day.
        var local = TimeZoneInfo.ConvertTime(now, city.TimeZone).Date.AddDays(1).AddHours(12);
        Tomorrow = new(new DateTimeOffset(local, city.TimeZone.GetUtcOffset(local)), city, hijriShift);
    }

    /// <summary>Next prayer to pray; sunrise is not a prayer so it is skipped.</summary>
    public PrayerMoment Next(DateTimeOffset now) => Today.Moments.Concat(Tomorrow.Moments).First(m => m.Prayer != Prayer.Sunrise && m.Date > now);

    /// <summary>The part of the day we are in; before Fajr it is still Isha.</summary>
    public Prayer Period(DateTimeOffset now) => Today.Moments.LastOrDefault(m => m.Date <= now)?.Prayer ?? Prayer.Isha;

    /// <summary>A prayer whose time came in (previous, now]. Old ones, e.g. after sleep, are dropped.</summary>
    public PrayerMoment? JustStarted(DateTimeOffset previous, DateTimeOffset now, double freshness = 120) =>
        Today.Moments.LastOrDefault(m => m.Prayer != Prayer.Sunrise && m.Date > previous && m.Date <= now && (now - m.Date).TotalSeconds < freshness);

    /// <summary>True for a minute from the call to prayer.</summary>
    public bool IsCalling(DateTimeOffset now) =>
        Today.Moments.Any(m => m.Prayer != Prayer.Sunrise && (now - m.Date).TotalSeconds is >= 0 and < 60);
}

public enum FastPhase { Fasting, Suhoor }

/// <summary>What a moment of Ramadan is waiting for: Maghrib by day, Fajr by night.
/// It starts at the Maghrib before the first day and ends at the Maghrib of the last.</summary>
public sealed record Fast(FastPhase Phase, DateTimeOffset End, int Day)
{
    public static Fast? At(DateTimeOffset now, PrayerSchedule s)
    {
        if (now >= s.Today[Prayer.Maghrib])
            return s.Tomorrow.Hijri.IsRamadan ? new(FastPhase.Suhoor, s.Tomorrow[Prayer.Fajr], s.Tomorrow.Hijri.Day) : null;
        if (!s.Today.Hijri.IsRamadan) return null;
        return now < s.Today[Prayer.Fajr] ? new(FastPhase.Suhoor, s.Today[Prayer.Fajr], s.Today.Hijri.Day) : new(FastPhase.Fasting, s.Today[Prayer.Maghrib], s.Today.Hijri.Day);
    }

    public double Remaining(DateTimeOffset now) => Math.Max(0, (End - now).TotalSeconds);

    /// <summary>Hours and minutes, or minutes alone in the last hour.</summary>
    public string RemainingText(DateTimeOffset now)
    {
        var m = (int)Math.Ceiling(Remaining(now) / 60);
        return m < 60 ? $"{m}د" : $"{m / 60}:{m % 60:00}";
    }
}

/// <summary>Where the sun (or, at night, the moon) is on the line under the island.</summary>
public sealed record Horizon
{
    public readonly record struct Mark(Prayer Prayer, double At);

    public bool IsNight { get; }
    /// <summary>0 at Fajr and 1 at Isha by day; 0 at Isha and 1 at Fajr by night.</summary>
    public double Progress { get; }
    /// <summary>0 on the horizon or below it, 1 at the highest point.</summary>
    public double Altitude { get; }
    /// <summary>Where each part of the day starts on the line.</summary>
    public IReadOnlyList<Mark> Marks { get; }

    public Horizon(DateTimeOffset now, PrayerSchedule schedule)
    {
        var day = schedule.Today;
        DateTimeOffset fajr = day[Prayer.Fajr], isha = day[Prayer.Isha];
        IsNight = now < fajr || now >= isha;
        if (IsNight)
        {
            // Before Fajr the night began yesterday, at nearly the same time as today's Isha.
            var start = now < fajr ? isha.AddDays(-1) : isha;
            var end = now < fajr ? fajr : schedule.Tomorrow[Prayer.Fajr];
            Progress = Step((now - start) / (end - start));
            Altitude = Math.Max(0, Math.Sin(Math.PI * Progress));
            Marks = [new(Prayer.Isha, 0), new(Prayer.Fajr, 1)];
        }
        else
        {
            var length = isha - fajr;
            Progress = Step((now - fajr) / length);
            var up = (now - day[Prayer.Sunrise]) / (day[Prayer.Maghrib] - day[Prayer.Sunrise]);
            Altitude = Step(Math.Sin(Math.PI * Math.Clamp(up, 0, 1)));
            Marks = day.Moments.Select(m => new Mark(m.Prayer, (m.Date - fajr) / length)).ToArray();
        }
    }

    // Steps of 1/500 are under half a point, so the line is redrawn every few minutes and not every second.
    private static double Step(double v) => Math.Round(Math.Clamp(v, 0, 1) * 500) / 500;

    public bool Equals(Horizon? o) => o is not null && IsNight == o.IsNight && Progress == o.Progress && Altitude == o.Altitude && Marks.SequenceEqual(o.Marks);
    public override int GetHashCode() => HashCode.Combine(IsNight, Progress, Altitude);
}
