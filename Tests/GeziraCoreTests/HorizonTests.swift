import Foundation
import Testing
@testable import GeziraCore

private let cairo = City.find("cairo")
private let noon = ISO8601DateFormatter().date(from: "2026-12-23T10:00:00Z")!

@Test func sunCrossesTheLineFromFajrToIsha() {
    let s = PrayerSchedule(now: noon, city: cairo), d = s.today
    let at = { (t: Date) in Horizon(now: t, schedule: s) }
    #expect(at(d[.fajr]).progress == 0 && !at(d[.fajr]).isNight && at(d[.fajr]).altitude == 0)
    #expect(at(d[.sunrise]).altitude == 0 && at(d[.maghrib]).altitude < 0.01)
    #expect(at(d[.dhuhr]).altitude > 0.98)
    #expect(at(d[.isha].addingTimeInterval(-1)).progress == 1)
    let marks = at(noon).marks.map(\.at)
    #expect(marks.count == 6 && marks == marks.sorted() && marks.first == 0 && marks.last == 1)
}

@Test func moonCrossesAtNightWithoutJumpingAtMidnight() {
    let s = PrayerSchedule(now: noon, city: cairo)
    #expect(Horizon(now: s.today[.isha], schedule: s).isNight && Horizon(now: s.today[.isha], schedule: s).progress == 0)
    let midnight = ISO8601DateFormatter().date(from: "2026-12-23T22:00:00Z")!
    let before = Horizon(now: midnight.addingTimeInterval(-1), schedule: s)
    let after = Horizon(now: midnight, schedule: PrayerSchedule(now: midnight, city: cairo))
    #expect(before.isNight && after.isNight && abs(before.progress - after.progress) < 0.01)
}

@Test func theLineGlowsForAMinuteAtEveryPrayerButNotSunrise() {
    let s = PrayerSchedule(now: noon, city: cairo), d = s.today
    #expect(s.isCalling(at: d[.asr]) && s.isCalling(at: d[.asr].addingTimeInterval(59)))
    #expect(!s.isCalling(at: d[.asr].addingTimeInterval(60)) && !s.isCalling(at: d[.asr].addingTimeInterval(-1)))
    #expect(!s.isCalling(at: d[.sunrise]))
}
