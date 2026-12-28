using System.Text.Json;
using System.Text.Json.Nodes;
using Gezira.Core;

namespace Gezira.Core.Tests;

[TestClass]
public class RecordsTests
{
    private static readonly DateTimeOffset Noon = new(DayKey.Date("2026-12-23")!.Value);
    private static DateTimeOffset Day(string s) => new(DayKey.Date(s)!.Value);

    [TestMethod]
    public void DayKeysRoundTripAndCrossYears()
    {
        Assert.AreEqual("2026-12-23", DayKey.Of(Noon));
        CollectionAssert.AreEqual(new[] { "2026-12-30", "2026-12-31", "2027-01-01" }, DayKey.Last(3, Day("2027-01-01")));
    }

    [TestMethod]
    public void TaskIsActiveOnlyInsideItsTime()
    {
        var t = new TaskItem("a", "2026-12-23", 600, 660);
        Assert.IsTrue(t.IsActive("2026-12-23", 600));
        Assert.IsFalse(t.IsActive("2026-12-23", 599) || t.IsActive("2026-12-23", 660) || t.IsActive("2026-12-24", 630));
        var late = new TaskItem("a", "2026-12-23", 1410, 30);
        Assert.IsTrue(late.IsActive("2026-12-23", 1430) && late.IsActive("2026-12-24", 10));
        Assert.IsFalse(late.IsActive("2026-12-23", 10) || late.IsActive("2026-12-24", 30));
    }

    [TestMethod]
    public void UnfinishedTasksCarryOverFinishedDoNot()
    {
        var r = new Records { Tasks = [new("old", "2026-12-22"), new("oldDone", "2026-12-22", isDone: true), new("late", "2026-12-23", 900, 960), new("early", "2026-12-23", 500, 520)] };
        CollectionAssert.AreEqual(new[] { "early", "late", "old" }, r.TasksFor("2026-12-23").Select(t => t.Title).ToArray());
    }

    [TestMethod]
    public void HabitsCountStartOverAndStreak()
    {
        var r = new Records();
        var two = new Habit("x", "s", 0, 2);
        r.TapHabit(two, "d"); Assert.AreEqual(0.5, r.HabitProgress(two, "d"));
        r.TapHabit(two, "d"); Assert.AreEqual(1, r.HabitProgress(two, "d"));
        r.TapHabit(two, "d"); Assert.AreEqual(0, r.HabitCount(two, "d"));
        var one = new Habit("x", "s", 0, 1);
        r.TapHabit(one, "2026-12-21"); r.TapHabit(one, "2026-12-22");
        Assert.AreEqual(2, r.HabitStreak(one, Noon));
        r.TapHabit(one, "2026-12-23");
        Assert.AreEqual(3, r.HabitStreak(one, Noon));
        Assert.AreEqual(0, r.HabitStreak(one, Day("2026-12-26")));
    }

    [TestMethod]
    public void WorshipCounts()
    {
        var r = new Records();
        foreach (var p in PrayerInfo.Obligatory) r.ToggleWorship(p.RecordId(), "2026-12-22");
        r.ToggleWorship("sunnah.dhuhr.before", "2026-12-22"); r.ToggleWorship(Records.Duha, "2026-12-22");
        Assert.IsTrue(r.PrayersDone("2026-12-22") == 5 && r.ExtrasDone("2026-12-22") == 2 && r.SunnahRakaas("2026-12-22") == 4 && r.PrayerStreak(Noon) == 1);
        Assert.AreEqual(12, Sunnah.All.Sum(s => s.Rakaas));
        r.ToggleWorship(Prayer.Fajr.RecordId(), "2026-12-22");
        Assert.AreEqual(4, r.PrayersDone("2026-12-22"));
    }

    [TestMethod]
    public void OlderFilesWithMissingFieldsStillLoad()
    {
        Assert.AreEqual(3, JsonSerializer.Deserialize<Records>("""{"tasks":[]}""", Json.Options)!.Habits.Count);
        var full = new Records();
        full.FocusLog["2026-12-23"] = new() { Minutes = 25, Sessions = 1 };
        full.ToggleWorship("duha", "2026-12-23");
        full.TapHabit(full.Habits[0], "2026-12-23");
        var json = JsonSerializer.Serialize(full, Json.Options);
        var back = JsonSerializer.Deserialize<Records>(json, Json.Options)!;
        Assert.AreEqual(json, JsonSerializer.Serialize(back, Json.Options));
        Assert.IsTrue(back.HabitCount(back.Habits[0], "2026-12-23") == 1 && back.IsDone("duha", "2026-12-23"));
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Records>("broken", Json.Options));
    }

    [TestMethod]
    public void CountdownPausesResumesAndFinishesOnce()
    {
        var c = new Countdown(300);
        c.Toggle(Noon);
        Assert.AreEqual(200, c.Remaining(Noon.AddSeconds(100)));
        c.Toggle(Noon.AddSeconds(100));
        Assert.AreEqual(200, c.Remaining(Noon.AddSeconds(1000)));
        c.Toggle(Noon.AddSeconds(1000));
        Assert.IsFalse(c.FinishIfDue(Noon.AddSeconds(1199)));
        Assert.IsTrue(c.FinishIfDue(Noon.AddSeconds(1200)));
        Assert.IsFalse(c.FinishIfDue(Noon.AddSeconds(1201)) || c.IsActive);
        Assert.AreEqual("1:05", Countdown.Format(65));
        Assert.AreEqual("1:01:01", Countdown.Format(3661));
    }

    [TestMethod]
    public void PomodoroRunsAllPhases()
    {
        var c = new FocusConfig { Work = 25, Total = 3, BeforeLong = 2 };
        var p = new Pomodoro(c);
        var t = Noon;
        p.Toggle(t);
        Assert.IsNull(p.Tick(c, t.AddSeconds(1499)));
        void Next(int seconds, FocusEventKind kind, FocusPhase phase)
        {
            t = t.AddSeconds(seconds);
            Assert.AreEqual(kind, p.Tick(c, t)?.Kind);
            Assert.AreEqual(phase, p.Phase);
        }
        Next(1500, FocusEventKind.WorkFinished, FocusPhase.ShortBreak);
        Next(300, FocusEventKind.BreakFinished, FocusPhase.Work);
        Next(1500, FocusEventKind.WorkFinished, FocusPhase.LongBreak);
        Next(900, FocusEventKind.BreakFinished, FocusPhase.Work);
        Next(1500, FocusEventKind.AllFinished, FocusPhase.Work);
        Assert.IsTrue(!p.Countdown.IsActive && p.Completed == 0);
    }

    [TestMethod]
    public void StopwatchPauses()
    {
        var s = new Stopwatch();
        s.Toggle(Noon); s.Toggle(Noon.AddSeconds(10));
        Assert.AreEqual(10, s.Elapsed(Noon.AddSeconds(100)));
        s.Toggle(Noon.AddSeconds(100));
        Assert.AreEqual(15, s.Elapsed(Noon.AddSeconds(105)));
    }

    [TestMethod]
    public void LinkCleaning()
    {
        Assert.AreEqual("https://shop.com/a?id=5", LinkCleaner.Clean("https://shop.com/a?id=5&utm_source=ig&fbclid=x"));
        Assert.AreEqual("https://youtu.be/abc", LinkCleaner.Clean("https://youtu.be/abc?si=zzz"));
        Assert.AreEqual("https://a.com/?q=%D9%82%26x#top", LinkCleaner.Clean("https://a.com/?q=%D9%82%26x&utm_medium=s#top"));
        foreach (var same in new[] { "https://shop.com/?si=real", "see https://a.com/?utm_source=x", "hello", "https://a.com/?" }) Assert.IsNull(LinkCleaner.Clean(same), same);
    }

    [TestMethod]
    public void LyricsParsing()
    {
        var l = Lyrics.Parse("[ar:x]\n[00:10.50] one\n[00:05.00][01:00.00]two\n[00:20.00]\n");
        CollectionAssert.AreEqual(new[] { "two", "one", "two" }, l.Select(x => x.Text).ToArray());
        Assert.AreEqual(-1, Lyrics.Index(l, 4));
        Assert.AreEqual(1, Lyrics.Index(l, 11));
    }

    [TestMethod]
    public void SpokenTime()
    {
        Assert.AreEqual("الساعة تسعة إلا ربع", ArabicText.SpokenTime(20, 45));
        foreach (var (h, m) in new[] { (0, 0), (11, 58), (23, 59) }) Assert.AreEqual("الساعة اتناشر", ArabicText.SpokenTime(h, m));
        Assert.AreEqual("الساعة واحدة ونص", ArabicText.SpokenTime(13, 30));
    }

    [TestMethod]
    public void YouTubeInputAndFeed()
    {
        Assert.AreEqual("https://www.youtube.com/watch?v=dQw4w9WgXcQ", YouTube.Destination("youtu.be/dQw4w9WgXcQ")?.AbsoluteUri);
        Assert.AreEqual("/results", YouTube.Destination("سورة الكهف")?.AbsolutePath);
        Assert.AreEqual("www.youtube.com", YouTube.Destination("https://evil.com/youtube.com")?.Host);
        Assert.IsFalse(YouTube.IsYouTube(new("https://notyoutube.com")));
        Assert.IsNull(YouTube.Destination("  "));
        var v = YouTube.ParseFeed("""
            <feed xmlns:yt="a"><title>Channel</title><entry><yt:videoId>tEteIRs6ma8</yt:videoId><title>A &amp; B</title>
            <author><name>Me</name></author><published>2026-12-01T10:00:00+00:00</published></entry></feed>
            """);
        Assert.IsTrue(v.Count == 1 && v[0].Title == "A & B" && v[0].Channel == "Me");
        Assert.AreEqual(0, YouTube.ParseFeed("<html><p>").Count);
    }

    // Readings

    private static string Letters(string s) => string.Concat(s.Where(c => c is >= '\u0621' and <= '\u064A' or '\u0671'));

    [TestMethod]
    public void EveryTextIsThere()
    {
        var r = Readings.All;
        Assert.AreEqual(114, Verse.Suras.Length);
        Assert.IsTrue(r.Verses.Length > 40 && r.Daily.Length > 50 && r.Verses.All(v => v.Text.Length > 0 && v.Meaning.Length > 0));
        Assert.IsTrue(r.Daily.Concat(r.Ramadan).Concat(r.LastTen).All(id => r.Find(id) is not null));
        Assert.IsTrue(r.Hadiths.All(h => h.Grade.StartsWith("صحيح", StringComparison.Ordinal) || h.Grade.StartsWith("حسن", StringComparison.Ordinal)));
        Assert.AreEqual("سورة الشرح، آية 5", r.Verses.First(v => v is { Sura: 94, Aya: 5 }).Reference);
        StringAssert.Contains(r.Find(r.Iftar.Hadith)!.Text, r.Iftar.Text);
    }

    /// <summary>A dhikr is quoted from its hadith, never written by hand.</summary>
    [TestMethod]
    public void AdhkarAreExactQuotations()
    {
        var r = Readings.All;
        foreach (var set in Enum.GetValues<DhikrSet>())
        {
            Assert.IsTrue(r[set].Length > 7);
            foreach (var d in r[set].Where(d => !d.IsQuran))
            {
                // Only the first of the evening is taken from the explanation, which has it in full.
                var fromExplanation = set == DhikrSet.Evening && d.Hadith == 5490;
                Assert.IsTrue(r.Hadiths.Any(h => (fromExplanation ? h.Explanation : h.Text).Contains(d.Text, StringComparison.Ordinal)), d.Text);
                Assert.IsNotNull(r.Find(d.Hadith));
            }
        }
        foreach (var set in new[] { DhikrSet.Morning, DhikrSet.Evening }) StringAssert.StartsWith(Letters(r[set].First(d => d.Hadith == 5490).Text), Letters("اللهم بك"));
    }

    [TestMethod]
    public void AdhkarComeInTheirTime()
    {
        var day = new PrayerSchedule(PrayerTests.At("2025-12-23T10:00:00Z"), City.Find("cairo")).Today;
        DhikrSet? Due(Prayer p, double minutes, params DhikrSet[] done) => DhikrSets.Due(day[p].AddMinutes(minutes), day, done.Contains);
        Assert.IsNull(Due(Prayer.Fajr, -30));
        Assert.AreEqual(DhikrSet.Morning, Due(Prayer.Fajr, 5));
        Assert.AreEqual(DhikrSet.Prayer, Due(Prayer.Fajr, 15));
        Assert.AreEqual(DhikrSet.Morning, Due(Prayer.Fajr, 15, DhikrSet.Prayer));
        Assert.IsNull(Due(Prayer.Dhuhr, 60));
        Assert.AreEqual(DhikrSet.Evening, Due(Prayer.Asr, 60));
        Assert.IsNull(Due(Prayer.Asr, 60, DhikrSet.Evening));
        Assert.IsNull(Due(Prayer.Isha, 120));
    }

    [TestMethod]
    public void CountingStopsAtItsNumberAndStartsOverTheNextDay()
    {
        var rec = new Records();
        var set = Readings.All[DhikrSet.Evening];
        for (var i = 0; i < set.Length; i++)
        {
            Assert.AreEqual(i, rec.NextDhikr("evening", set, "2026-12-27"));
            for (var n = 0; n < set[i].Times + 2; n++) rec.SayDhikr("evening", i, set, "2026-12-27");
            Assert.AreEqual(set[i].Times, rec.DhikrCount("evening", i, "2026-12-27"));
        }
        Assert.IsNull(rec.NextDhikr("evening", set, "2026-12-27"));
        Assert.AreEqual(0, rec.NextDhikr("evening", set, "2026-12-28"));
        rec.SayDhikr("morning", 0, Readings.All[DhikrSet.Morning], "2026-12-28");
        CollectionAssert.AreEqual(new[] { "morning" }, rec.DhikrCounts.Keys.ToArray());
    }

    // Games

    [TestMethod]
    public void MonthGridStartsOnSaturday()
    {
        var w = MonthGrid.Weeks(new(2026, 12, 23));
        CollectionAssert.AreEqual(new[] { null, null, null, "2026-12-01", "2026-12-02", "2026-12-03", "2026-12-04" }, w[0]);
        Assert.AreEqual(31, w.SelectMany(x => x).Count(x => x is not null));
        Assert.AreEqual(6, MonthGrid.Weeks(new(2027, 1, 10)).Count);
    }

    [TestMethod]
    public void TicTacToeComputerNeverLoses()
    {
        static void Explore(TicTacToe b)
        {
            foreach (var i in b.Free)
            {
                var n = b.Copy();
                n.Play(i, Mark.X);
                Assert.AreNotEqual(Mark.X, n.Winner);
                if (n.BestMove(Mark.O) is { } m) { n.Play(m, Mark.O); if (!n.IsOver) Explore(n); }
            }
        }
        Explore(new());
        var win = new TicTacToe();
        win.Play(0, Mark.O); win.Play(4, Mark.X); win.Play(1, Mark.O); win.Play(8, Mark.X);
        Assert.AreEqual(2, win.BestMove(Mark.O));
    }

    [TestMethod]
    public void SlidingTiles()
    {
        CollectionAssert.AreEqual(new[] { 4, 4, 0, 0 }, Game2048.Slide([2, 2, 2, 2]).Line);
        CollectionAssert.AreEqual(new[] { 4, 4, 0, 0 }, Game2048.Slide([4, 2, 2, 0]).Line);
        var g = new Game2048([2, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        Assert.IsTrue(g.Move(Direction.Down) && g.Cells[12] == 4 && g.Score == 4 && g.Cells.Count(v => v != 0) == 2);
        var stuck = new Game2048([2, 4, 2, 4, 4, 2, 4, 2, 2, 4, 2, 4, 4, 2, 4, 2]);
        Assert.IsTrue(!stuck.Move(Direction.Left) && stuck.IsOver);
    }

    [TestMethod]
    public void SnakeGrowsWrapsAndDies()
    {
        var s = new Snake(9, 5) { Food = new(4, 2) };
        s.Step();
        Assert.IsTrue(s.Score == 1 && s.Body.Count == 4);
        s.Food = new(0, 0);
        s.Turn(Direction.Left);
        s.Step();
        Assert.AreEqual(new Snake.Point(5, 2), s.Body[0]); // it cannot reverse
        for (var i = 0; i < 4; i++) s.Step();
        Assert.IsTrue(s.Body[0] == new Snake.Point(0, 2) && !s.IsOver);
        foreach (var x in new[] { 1, 2 }) { s.Food = new(x, 2); s.Step(); }
        s.Turn(Direction.Down); s.Step(); s.Turn(Direction.Left); s.Step(); s.Turn(Direction.Up); s.Step();
        Assert.IsTrue(s.IsOver);
    }

    [TestMethod]
    public void MemoryPairs()
    {
        var m = new MemoryGame([0, 1, 0, 1]);
        m.Flip(0); m.Flip(0);
        Assert.AreEqual(1, m.Open.Count);
        m.Flip(1);
        Assert.IsTrue(m.Tries == 1 && m.IsUp(1));
        m.Flip(2); m.Flip(0);
        Assert.IsTrue(m.IsMatched(0) && m.Open.Count == 0);
        m.Flip(1); m.Flip(3);
        Assert.IsTrue(m.IsOver && m.Tries == 3);
    }

    // The AI connection

    private static JsonObject? Ask(string s, ref string client, Func<string, JsonObject, string>? call = null) =>
        Mcp.Reply(s, "1", ref client, call ?? ((n, _) => n)) is { } r ? JsonNode.Parse(r) as JsonObject : null;
    private static JsonObject? Ask(string s, Func<string, JsonObject, string>? call = null) { var c = ""; return Ask(s, ref c, call); }

    [TestMethod]
    public void ItIntroducesItself()
    {
        var client = "";
        var r = Ask("""{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"2025-06-18","clientInfo":{"name":"claude-code\n"}}}""", ref client);
        Assert.AreEqual("2025-06-18", (string?)r!["result"]!["protocolVersion"]);
        Assert.AreEqual("claude-code", client);
        Assert.AreEqual(Mcp.Versions[0], (string?)Ask("""{"id":1,"method":"initialize","params":{"protocolVersion":"1999-01-01"}}""")!["result"]!["protocolVersion"]);
        Assert.IsNull(Ask("""{"jsonrpc":"2.0","method":"notifications/initialized"}"""));
    }

    [TestMethod]
    public void EveryToolListedCanBeCalled()
    {
        var tools = (JsonArray)Ask("""{"id":"a","method":"tools/list"}""")!["result"]!["tools"]!;
        Assert.AreEqual(6, tools.Count);
        foreach (var t in tools)
        {
            var name = (string)t!["name"]!;
            var a = name switch { "add_tasks" => """{"tasks":[{"title":"x"}]}""", "set_task_done" => $$"""{"id":"{{Guid.NewGuid()}}"}""", "show_alert" => """{"text":"x"}""", _ => "{}" };
            McpCommand.Parse(name, (JsonObject)JsonNode.Parse(a)!);
            Assert.IsFalse((bool)t["annotations"]!["destructiveHint"]!);
        }
    }

    [TestMethod]
    public void MistakesAreAnswered()
    {
        Assert.AreEqual(-32700, (int)Ask("not json")!["error"]!["code"]!);
        Assert.IsTrue(Ask("not json")!.ContainsKey("id"));
        Assert.AreEqual(-32601, (int)Ask("""{"id":1,"method":"resources/list"}""")!["error"]!["code"]!);
        Assert.IsTrue((bool)Ask("""{"id":1,"method":"tools/call","params":{"name":"x"}}""", (_, _) => throw new McpFailure("no"))!["result"]!["isError"]!);
        Assert.IsFalse((bool)Ask("""{"id":1,"method":"tools/call","params":{"name":"get_day"}}""")!["result"]!["isError"]!);
    }

    [TestMethod]
    public void AiTasksAreChecked()
    {
        static McpCommand Add(string t) => McpCommand.Parse("add_tasks", (JsonObject)JsonNode.Parse($$"""{"tasks":[{{t}}]}""")!);
        Assert.AreEqual(new McpCommand.NewTask("الجيم", null, 1080, 1110), ((McpCommand.Add)Add("""{"title":" الجيم\n","start":"18:00"}""")).Tasks[0]);
        Assert.AreEqual(new McpCommand.NewTask("x", "2027-02-08", 545, 600), ((McpCommand.Add)Add("""{"title":"x","date":"2027-02-08","start":"9:05","end":"10:00"}""")).Tasks[0]);
        foreach (var bad in new[] { "{}", "5", """{"title":" "}""", """{"title":"x","start":"25:00"}""", """{"title":"x","start":"9"}""", """{"title":"x","end":"9:00"}""",
                     """{"title":"x","start":"9:00","end":"8:00"}""", """{"title":"x","date":"2027-02-31"}""", """{"title":"x","date":"tomorrow"}""" })
            Assert.ThrowsException<McpFailure>(() => Add(bad), bad);
        Assert.ThrowsException<McpFailure>(() => McpCommand.Parse("start_focus", new() { ["minutes"] = 500 }));
        Assert.ThrowsException<McpFailure>(() => McpCommand.Parse("delete_task", []));
    }

    [TestMethod]
    public void TheSettingsFileKeepsWhatItHad()
    {
        var kept = JsonNode.Parse(Mcp.Settings("""{"preferences":{"x":1791734895673},"mcpServers":{"other":{"command":"y"},"gezira":{"command":"old"}}}""", @"C:\a b\Gezira.exe"))!;
        Assert.AreEqual(1791734895673, (long)kept["preferences"]!["x"]!);
        Assert.AreEqual("y", (string?)kept["mcpServers"]!["other"]!["command"]);
        Assert.AreEqual(@"C:\a b\Gezira.exe", (string?)kept["mcpServers"]!["gezira"]!["command"]);
        Assert.AreEqual(1, ((JsonObject)JsonNode.Parse(Mcp.Settings(" \n", "x"))!).Count);
        foreach (var bad in new[] { """{"a":1,{"mcpServers":{}}}""", "[]", """{"mcpServers":[]}""" }) Assert.ThrowsException<McpFailure>(() => Mcp.Settings(bad, "x"), bad);
    }

    // Calendar files

    private static List<CalendarEvent> Read(string events, string from, string to) =>
        Ics.Read($"BEGIN:VCALENDAR\r\n{events.ReplaceLineEndings("\r\n")}\r\nEND:VCALENDAR", PrayerTests.At(from), PrayerTests.At(to));

    [TestMethod]
    public void CalendarEventsAreRead()
    {
        var e = Read("""
            BEGIN:VEVENT
            UID:1
            DTSTART;TZID=Africa/Cairo:20261228T150000
            DTEND;TZID=Africa/Cairo:20261228T160000
            SUMMARY:اجتماع\, مع ال
             عميل
            LOCATION:https://meet.google.com/abc
            BEGIN:VALARM
            DESCRIPTION:no
            DURATION:PT5M
            END:VALARM
            END:VEVENT
            BEGIN:VEVENT
            UID:2
            DTSTART;VALUE=DATE:20261228
            SUMMARY:سفر
            END:VEVENT
            BEGIN:VEVENT
            UID:3
            STATUS:CANCELLED
            DTSTART:20261228T100000Z
            SUMMARY:x
            END:VEVENT
            """, "2026-12-27T00:00:00Z", "2026-12-30T00:00:00Z");
        Assert.AreEqual(2, e.Count);
        Assert.IsTrue(e[0].IsAllDay && (e[0].End - e[0].Start).TotalDays == 1);
        Assert.AreEqual("اجتماع, مع العميل", e[1].Title);
        Assert.AreEqual(PrayerTests.At("2026-12-28T13:00:00Z"), e[1].Start);
        Assert.AreEqual("https://meet.google.com/abc", e[1].Link);
    }

    [TestMethod]
    public void RepeatingEventsFollowTheirRule()
    {
        string[] Days(string rule, string extra = "") => [.. Read($"""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261201T100000Z
            DTEND:20261201T110000Z
            RRULE:{rule}{extra}
            SUMMARY:x
            END:VEVENT
            """, "2026-12-01T00:00:00Z", "2027-02-01T00:00:00Z").Select(e => e.Start.UtcDateTime.ToString("MM-dd"))];
        CollectionAssert.AreEqual(new[] { "12-01", "12-03", "12-08", "12-10" }, Days("FREQ=WEEKLY;BYDAY=TU,TH;COUNT=4"));
        CollectionAssert.AreEqual(new[] { "12-01", "12-15" }, Days("FREQ=WEEKLY;INTERVAL=2;UNTIL=20261220T000000Z"));
        CollectionAssert.AreEqual(new[] { "12-01", "12-03" }, Days("FREQ=DAILY;COUNT=3", "\r\nEXDATE:20261202T100000Z"));
        CollectionAssert.AreEqual(new[] { "12-01", "01-05" }, Days("FREQ=MONTHLY;BYDAY=1TU"));
        CollectionAssert.AreEqual(new[] { "12-25", "01-29" }, Days("FREQ=MONTHLY;BYDAY=-1FR"));
        CollectionAssert.AreEqual(new[] { "12-01" }, Days("FREQ=YEARLY"));
    }

    [TestMethod]
    public void AMovedTimeReplacesItsOwn()
    {
        var e = Read("""
            BEGIN:VEVENT
            UID:1
            DTSTART:20261201T100000Z
            RRULE:FREQ=DAILY;COUNT=3
            SUMMARY:x
            END:VEVENT
            BEGIN:VEVENT
            UID:1
            RECURRENCE-ID:20261202T100000Z
            DTSTART:20261202T150000Z
            SUMMARY:moved
            END:VEVENT
            """, "2026-12-01T00:00:00Z", "2026-12-10T00:00:00Z");
        CollectionAssert.AreEqual(new[] { 10, 15, 10 }, e.Select(x => x.Start.UtcDateTime.Hour).ToArray());
    }
}
