import Foundation
import Testing
@testable import GeziraCore

private let noon = DayKey.date("2026-12-23")!

@Test func dayKeysRoundTripAndCrossYears() {
    #expect(DayKey.of(noon) == "2026-12-23")
    #expect(DayKey.last(3, endingAt: DayKey.date("2027-01-01")!) == ["2026-12-30", "2026-12-31", "2027-01-01"])
}

@Test func taskIsActiveOnlyInsideItsTime() {
    let t = TaskItem(title: "a", day: "2026-12-23", start: 600, end: 660)
    #expect(!t.isActive(on: "2026-12-23", minute: 599))
    #expect(t.isActive(on: "2026-12-23", minute: 600))
    #expect(!t.isActive(on: "2026-12-23", minute: 660))
    #expect(!t.isActive(on: "2026-12-24", minute: 630))
}

@Test func taskPastMidnight() {
    let t = TaskItem(title: "a", day: "2026-12-23", start: 1410, end: 30)
    #expect(t.isActive(on: "2026-12-23", minute: 1430))
    #expect(!t.isActive(on: "2026-12-23", minute: 10))
    #expect(t.isActive(on: "2026-12-24", minute: 10))
    #expect(!t.isActive(on: "2026-12-24", minute: 30))
}

@Test func unfinishedTasksCarryOverFinishedDoNot() {
    var r = Records()
    r.tasks = [TaskItem(title: "old", day: "2026-12-22"), TaskItem(title: "oldDone", day: "2026-12-22", isDone: true),
               TaskItem(title: "late", day: "2026-12-23", start: 900, end: 960), TaskItem(title: "early", day: "2026-12-23", start: 500, end: 520)]
    #expect(r.tasks(for: "2026-12-23").map(\.title) == ["early", "late", "old"])
}

@Test func habitTapsCountUpThenStartOver() {
    var r = Records()
    let h = Habit(name: "x", symbol: "s", color: 0, target: 2)
    r.habits = [h]
    r.tapHabit(h, "d"); #expect(r.habitProgress(h, "d") == 0.5)
    r.tapHabit(h, "d"); #expect(r.habitProgress(h, "d") == 1)
    r.tapHabit(h, "d"); #expect(r.habitCount(h, "d") == 0)
}

@Test func streakIgnoresUnfinishedToday() {
    var r = Records()
    let h = Habit(name: "x", symbol: "s", color: 0, target: 1)
    r.tapHabit(h, "2026-12-21"); r.tapHabit(h, "2026-12-22")
    #expect(r.habitStreak(h, today: noon) == 2)
    r.tapHabit(h, "2026-12-23")
    #expect(r.habitStreak(h, today: noon) == 3)
    #expect(r.habitStreak(h, today: DayKey.date("2026-12-26")!) == 0)
}

@Test func worshipCounts() {
    var r = Records()
    for p in Prayer.obligatory { r.toggleWorship(p.recordID, "2026-12-22") }
    r.toggleWorship("sunnah.dhuhr.before", "2026-12-22"); r.toggleWorship(Records.duha, "2026-12-22")
    #expect(r.prayersDone("2026-12-22") == 5)
    #expect(r.extrasDone("2026-12-22") == 2)
    #expect(r.sunnahRakaas("2026-12-22") == 4)
    #expect(r.prayerStreak(today: noon) == 1)
    #expect(Sunnah.all.reduce(0) { $0 + $1.rakaas } == 12)
    r.toggleWorship(Prayer.fajr.recordID, "2026-12-22")
    #expect(r.prayersDone("2026-12-22") == 4)
}

@Test func olderFilesWithMissingFieldsStillLoad() throws {
    let r = try LenientJSON.decode(Data(#"{"tasks":[]}"#.utf8), over: Records())
    #expect(r.habits.count == 3)
    var full = Records(); full.focusLog["2026-12-23"] = FocusDay(minutes: 25, sessions: 1)
    full.worshipLog["2026-12-23"] = ["duha"]
    #expect(try LenientJSON.decode(JSONEncoder().encode(full), over: Records()) == full)
    #expect(throws: (any Error).self) { try LenientJSON.decode(Data("broken".utf8), over: Records()) }
}

@Test func pomodoroRunsAllPhases() {
    var c = FocusConfig(); c.work = 25; c.total = 3; c.beforeLong = 2
    var p = Pomodoro(config: c), t = noon
    p.toggle(at: t)
    #expect(p.tick(c, at: t + 1499) == nil)
    t += 1500; #expect(p.tick(c, at: t) == .workFinished(minutes: 25)); #expect(p.phase == .shortBreak && p.countdown.isRunning)
    t += 300; #expect(p.tick(c, at: t) == .breakFinished); #expect(p.phase == .work)
    t += 1500; #expect(p.tick(c, at: t) == .workFinished(minutes: 25)); #expect(p.phase == .longBreak)
    t += 900; #expect(p.tick(c, at: t) == .breakFinished)
    t += 1500; #expect(p.tick(c, at: t) == .allFinished(minutes: 25)); #expect(!p.countdown.isActive && p.completed == 0)
}

@Test func stopwatchPauses() {
    var s = Stopwatch()
    s.toggle(at: noon); s.toggle(at: noon + 10)
    #expect(s.elapsed(at: noon + 100) == 10)
    s.toggle(at: noon + 100)
    #expect(s.elapsed(at: noon + 105) == 15)
}

@Test func linkCleaning() {
    #expect(LinkCleaner.clean("https://shop.com/a?id=5&utm_source=ig&fbclid=x") == "https://shop.com/a?id=5")
    #expect(LinkCleaner.clean("https://youtu.be/abc?si=zzz") == "https://youtu.be/abc")
    #expect(LinkCleaner.clean("https://shop.com/?si=real") == nil)
    #expect(LinkCleaner.clean("https://a.com/?q=%D9%82%26x&utm_medium=s#top") == "https://a.com/?q=%D9%82%26x#top")
    #expect(LinkCleaner.clean("see https://a.com/?utm_source=x") == nil)
    #expect(LinkCleaner.clean("hello") == nil)
}

@Test func lyricsParsing() {
    let l = Lyrics.parse("[ar:x]\n[00:10.50] one\n[00:05.00][01:00.00]two\n[00:20.00]\n")
    #expect(l.map(\.text) == ["two", "one", "two"])
    #expect(Lyrics.index(in: l, at: 4) == nil)
    #expect(Lyrics.index(in: l, at: 11) == 1)
}

@Test func spokenTime() {
    #expect(ArabicText.spokenTime(hour: 20, minute: 45) == "الساعة تسعة إلا ربع")
    #expect(ArabicText.spokenTime(hour: 0, minute: 0) == "الساعة اتناشر")
    #expect(ArabicText.spokenTime(hour: 11, minute: 58) == "الساعة اتناشر")
    #expect(ArabicText.spokenTime(hour: 23, minute: 59) == "الساعة اتناشر")
    #expect(ArabicText.spokenTime(hour: 13, minute: 30) == "الساعة واحدة ونص")
}

@Test func youtubeInput() {
    #expect(YouTube.destination(for: "youtu.be/dQw4w9WgXcQ")?.absoluteString == "https://www.youtube.com/watch?v=dQw4w9WgXcQ")
    #expect(YouTube.destination(for: "سورة الكهف")?.path == "/results")
    #expect(YouTube.destination(for: "https://evil.com/youtube.com")?.host == "www.youtube.com")
    #expect(!YouTube.isYouTube(URL(string: "https://notyoutube.com")!))
    #expect(YouTube.destination(for: "  ") == nil)
}

@Test func youtubeFeed() {
    let xml = """
    <feed xmlns:yt="a"><title>Channel</title><entry><yt:videoId>tEteIRs6ma8</yt:videoId><title>A &amp; B</title>
    <author><name>Me</name></author><published>2026-12-01T10:00:00+00:00</published></entry></feed>
    """
    let v = YouTube.parseFeed(Data(xml.utf8))
    #expect(v.count == 1 && v[0].title == "A & B" && v[0].channel == "Me")
}
