using System.Globalization;
using Gezira.Core;

namespace Gezira.Core.Tests;

/// <summary>The same checks as the Mac app's, with the same expected times.</summary>
[TestClass]
public class PrayerTests
{
    private static readonly City Cairo = City.Find("cairo");
    private static readonly DateTimeOffset Noon = At("2026-12-23T10:00:00Z");
    internal static DateTimeOffset At(string s) => DateTimeOffset.Parse(s, CultureInfo.InvariantCulture);

    private static void Expect(string city, string day, string[] times, int tolerance)
    {
        var c = City.Find(city);
        foreach (var (m, t) in new PrayerDay(At(day), c).Moments.Zip(times))
        {
            var local = TimeZoneInfo.ConvertTime(m.Date, c.TimeZone).TimeOfDay;
            var off = Math.Abs((local - TimeSpan.Parse(t, CultureInfo.InvariantCulture)).TotalMinutes);
            Assert.IsTrue(off <= tolerance, $"{city} {m.Prayer} {local} and not {t}");
        }
    }

    [TestMethod] public void CairoWinter() => Expect("cairo", "2026-12-23T10:00:00Z", ["5:15", "6:47", "11:54", "14:41", "17:00", "18:23"], 2);
    [TestMethod] public void CairoSummerUsesDaylightTime() => Expect("cairo", "2026-06-21T10:00:00Z", ["4:08", "5:54", "12:57", "16:32", "19:59", "21:32"], 3);
    [TestMethod]
    public void GulfReferenceTimes()
    {
        Expect("makkah", "2026-12-23T10:00:00Z", ["5:33", "6:55", "12:20", "15:24", "17:45", "19:15"], 2);
        Expect("kuwait", "2026-12-23T10:00:00Z", ["5:14", "6:39", "11:47", "14:36", "16:55", "18:18"], 2);
    }

    [TestMethod]
    public void MakkahIshaIsFixedAndLongerInRamadan()
    {
        var winter = new PrayerDay(Noon, City.Find("makkah"));
        Assert.AreEqual(90, (winter[Prayer.Isha] - winter[Prayer.Maghrib]).TotalMinutes);
        var ramadan = new PrayerDay(At("2026-03-01T10:00:00Z"), City.Find("makkah"));
        Assert.AreEqual(120, (ramadan[Prayer.Isha] - ramadan[Prayer.Maghrib]).TotalMinutes);
    }

    [TestMethod]
    public void TimesAreOrderedAllYearInEveryCity()
    {
        foreach (var city in City.All)
            for (var d = 0; d < 365; d += 5)
            {
                var m = new PrayerDay(At("2026-01-01T10:00:00Z").AddDays(d), city).Moments;
                Assert.IsTrue(m.Zip(m.Skip(1)).All(p => p.First.Date < p.Second.Date), $"{city.Id} day {d}");
            }
    }

    [TestMethod]
    public void NextRollsOverToTomorrowAndSkipsSunrise()
    {
        var night = At("2026-12-23T20:00:00Z");
        var s = new PrayerSchedule(night, Cairo);
        Assert.AreEqual(s.Tomorrow[Prayer.Fajr], s.Next(night).Date);
        Assert.AreEqual(Prayer.Dhuhr, s.Next(s.Today[Prayer.Fajr]).Prayer);
        Assert.AreEqual(Prayer.Isha, s.Period(s.Today[Prayer.Fajr].AddMinutes(-1)));
    }

    [TestMethod] public void FridayIsJumua() => Assert.AreEqual("الجمعة", new PrayerDay(At("2026-12-25T10:00:00Z"), Cairo).Moments[2].Name);

    [TestMethod]
    public void PrayerAlertFiresOnceAndNotAfterLongSleep()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        var asr = s.Today[Prayer.Asr];
        Assert.AreEqual(Prayer.Asr, s.JustStarted(asr.AddSeconds(-1), asr)?.Prayer);
        Assert.IsNull(s.JustStarted(asr, asr.AddSeconds(1)));
        Assert.IsNull(s.JustStarted(asr.AddSeconds(-600), asr.AddSeconds(600)));
    }

    [TestMethod]
    public void SunCrossesTheLineFromFajrToIsha()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        var d = s.Today;
        Horizon H(DateTimeOffset t) => new(t, s);
        Assert.IsTrue(H(d[Prayer.Fajr]) is { Progress: 0, IsNight: false, Altitude: 0 });
        Assert.IsTrue(H(d[Prayer.Sunrise]).Altitude == 0 && H(d[Prayer.Maghrib]).Altitude < 0.01 && H(d[Prayer.Dhuhr]).Altitude > 0.98);
        Assert.AreEqual(1, H(d[Prayer.Isha].AddSeconds(-1)).Progress);
        var marks = H(Noon).Marks.Select(m => m.At).ToArray();
        Assert.IsTrue(marks.Length == 6 && marks.SequenceEqual(marks.Order()) && marks[0] == 0 && marks[^1] == 1);
    }

    [TestMethod]
    public void MoonCrossesAtNightWithoutJumpingAtMidnight()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        Assert.IsTrue(new Horizon(s.Today[Prayer.Isha], s) is { IsNight: true, Progress: 0 });
        var midnight = At("2026-12-23T22:00:00Z");
        Horizon before = new(midnight.AddSeconds(-1), s), after = new(midnight, new PrayerSchedule(midnight, Cairo));
        Assert.IsTrue(before.IsNight && after.IsNight && Math.Abs(before.Progress - after.Progress) < 0.01);
    }

    [TestMethod]
    public void TheLineGlowsForAMinuteAtEveryPrayerButNotSunrise()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        var asr = s.Today[Prayer.Asr];
        Assert.IsTrue(s.IsCalling(asr) && s.IsCalling(asr.AddSeconds(59)));
        Assert.IsFalse(s.IsCalling(asr.AddSeconds(60)) || s.IsCalling(asr.AddSeconds(-1)) || s.IsCalling(s.Today[Prayer.Sunrise]));
    }

    // Ramadan 1448 is 8 February to 8 March 2027 in the Umm al-Qura calendar. Cairo is two hours ahead of UTC all through it.
    private static Fast? FastAt(string local, int shift = 0)
    {
        var now = At(local + ":00+02:00");
        return Fast.At(now, new PrayerSchedule(now, Cairo, shift));
    }

    [TestMethod]
    public void TheDayKnowsItsHijriDate()
    {
        HijriDay H(string s, int shift = 0) => new PrayerDay(At(s), Cairo, shift).Hijri;
        Assert.AreEqual(8, H("2027-02-07T10:00:00Z").Month);
        Assert.AreEqual(new HijriDay(1448, 9, 1), H("2027-02-08T10:00:00Z"));
        Assert.AreEqual(new HijriDay(1448, 9, 1), H("2027-02-09T10:00:00Z", 1));
        Assert.AreEqual(new HijriDay(1448, 9, 1), H("2027-02-07T10:00:00Z", -1));
    }

    [TestMethod]
    public void RamadanStartsAndEndsByItself()
    {
        foreach (var t in new[] { "2026-12-27T13:00", "2027-02-07T03:00", "2027-02-07T13:00", "2027-03-08T21:00", "2027-03-09T13:00" }) Assert.IsNull(FastAt(t), t);
        var f = FastAt("2027-02-07T21:00")!;
        Assert.IsTrue(f.Phase == FastPhase.Suhoor && f.Day == 1);
        Assert.AreEqual(new PrayerDay(At("2027-02-08T10:00:00Z"), Cairo)[Prayer.Fajr], f.End);
        Assert.AreEqual(f, FastAt("2027-02-08T02:00"));
        Assert.AreEqual(FastPhase.Fasting, FastAt("2027-03-08T15:00")?.Phase);
    }

    [TestMethod]
    public void FastingRunsFromFajrToMaghrib()
    {
        var day = new PrayerDay(At("2027-02-10T10:00:00Z"), Cairo);
        var s = new PrayerSchedule(day[Prayer.Dhuhr], Cairo);
        Assert.AreEqual(FastPhase.Suhoor, Fast.At(day[Prayer.Fajr].AddSeconds(-1), s)?.Phase);
        Assert.AreEqual(new Fast(FastPhase.Fasting, day[Prayer.Maghrib], 3), Fast.At(day[Prayer.Fajr], s));
        Assert.AreEqual(FastPhase.Suhoor, Fast.At(day[Prayer.Maghrib], s)?.Phase);
    }

    [TestMethod]
    public void TheSightingCanMoveIt()
    {
        Assert.IsNull(FastAt("2027-02-08T13:00", 1));
        Assert.AreEqual(1, FastAt("2027-02-08T21:00", 1)?.Day);
        Assert.AreEqual(FastPhase.Fasting, FastAt("2027-02-07T13:00", -1)?.Phase);
    }

    [TestMethod]
    public void RemainingTimeIsShort()
    {
        var f = FastAt("2027-02-10T13:00")!;
        Assert.AreEqual("2:14", f.RemainingText(f.End.AddMinutes(-134)));
        Assert.AreEqual("1:00", f.RemainingText(f.End.AddMinutes(-60)));
        Assert.AreEqual("14د", f.RemainingText(f.End.AddMinutes(-14).AddSeconds(20)));
    }

    // The sky

    [TestMethod]
    public void NightHasStarsAndNoonDoesNot()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        double Stars(DateTimeOffset t) => new SkyColors(t, s).Stars;
        Assert.AreEqual(1, Stars(s.Today[Prayer.Fajr].AddHours(-3)));
        Assert.AreEqual(1, Stars(s.Today[Prayer.Isha].AddHours(3)));
        Assert.AreEqual(0, Stars(s.Today[Prayer.Dhuhr]));
        Assert.AreEqual(Rgb.Hex(0xDD7440), new SkyColors(s.Today[Prayer.Maghrib], s).Low);
    }

    [TestMethod]
    public void WhiteTextIsReadableAllDay()
    {
        var s = new PrayerSchedule(Noon, Cairo);
        for (var m = 0; m < 1440; m += 5)
        {
            var c = new SkyColors(s.Today[Prayer.Fajr].AddHours(-5).AddMinutes(m), s);
            foreach (var back in new[] { c.Top, c.Middle, c.Ground }) Assert.IsTrue(back.Contrast(Rgb.Hex(0xFFFFFF)) >= 4.5, $"minute {m}");
        }
    }

    [TestMethod]
    public void AxisRunsRightToLeftAndBack()
    {
        var a = new DayAxis([313, 408, 714, 882, 1020, 1103], [], 1040);
        Assert.IsTrue(a.X(a.Start) == 1004 && a.X(a.End) == 36 && a.X(600) > a.X(700) && a.End == 1380 && a.X(0) == 1004);
        Assert.AreEqual(777, a.Minute(a.X(777)), 0.001);
        var wide = new DayAxis([313, 1103], [120, 1430], 1040);
        Assert.IsTrue(wide.Start == 120 && wide.End == 1430);
        CollectionAssert.AreEqual(new int?[] { 0, 1, 0, null }, DayAxis.Rows([(0, 10), (5, 20), (30, 40), (6, 9)], 2));
    }
}
