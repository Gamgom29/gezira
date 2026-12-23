import Foundation
import Testing
@testable import GeziraCore

private func date(_ s: String) -> Date { ISO8601DateFormatter().date(from: s)! }

private func minutes(_ d: Date, _ city: City) -> Int {
    var c = Calendar(identifier: .gregorian); c.timeZone = city.timeZone
    return c.component(.hour, from: d) * 60 + c.component(.minute, from: d)
}

/// Compares against expected local "H:mm" with a small tolerance.
private func expect(_ city: String, _ day: String, _ times: [String], within tolerance: Int) {
    let c = City.find(city)
    let result = PrayerDay(date: date(day), city: c)
    for (m, t) in zip(result.moments, times) {
        let p = t.split(separator: ":").map { Int($0)! }
        #expect(abs(minutes(m.date, c) - (p[0] * 60 + p[1])) <= tolerance, "\(m.prayer) \(minutes(m.date, c) / 60):\(minutes(m.date, c) % 60) vs \(t)")
    }
}

@Test func cairoWinter() {
    expect("cairo", "2026-12-23T10:00:00Z", ["5:15", "6:47", "11:54", "14:41", "17:00", "18:23"], within: 2)
}

@Test func cairoSummerUsesDaylightTime() {
    expect("cairo", "2026-06-21T10:00:00Z", ["4:08", "5:54", "12:57", "16:32", "19:59", "21:32"], within: 3)
}

@Test func makkahIshaIsNinetyMinutesAfterMaghrib() {
    let day = PrayerDay(date: date("2026-12-23T10:00:00Z"), city: .find("makkah"))
    #expect(day[.isha].timeIntervalSince(day[.maghrib]) == 90 * 60)
}

@Test func makkahIshaIsLongerInRamadan() {
    let day = PrayerDay(date: date("2026-03-01T10:00:00Z"), city: .find("makkah"))
    #expect(day[.isha].timeIntervalSince(day[.maghrib]) == 120 * 60)
}

@Test func timesAreOrderedAllYearInEveryCity() {
    for city in City.all {
        for d in stride(from: 0, to: 365, by: 5) {
            let m = PrayerDay(date: date("2026-01-01T10:00:00Z").addingTimeInterval(Double(d) * 86400), city: city).moments
            #expect(zip(m, m.dropFirst()).allSatisfy { $0.date < $1.date }, "\(city.id) day \(d)")
        }
    }
}

@Test func nextRollsOverToTomorrowAndSkipsSunrise() {
    let cairo = City.find("cairo")
    let night = date("2026-12-23T20:00:00Z")
    let s = PrayerSchedule(now: night, city: cairo)
    #expect(s.next(after: night).prayer == .fajr)
    #expect(s.next(after: night).date == s.tomorrow[.fajr])
    #expect(s.next(after: s.today[.fajr]).prayer == .dhuhr)
    #expect(s.period(at: s.today[.fajr].addingTimeInterval(-60)) == .isha)
}

@Test func fridayIsJumua() {
    let s = PrayerDay(date: date("2026-12-25T10:00:00Z"), city: .find("cairo"))
    #expect(s.moments[Prayer.dhuhr.rawValue].name == "الجمعة")
}

@Test func prayerAlertFiresOnceAndNotAfterLongSleep() {
    let s = PrayerSchedule(now: date("2026-12-23T10:00:00Z"), city: .find("cairo"))
    let asr = s.today[.asr]
    #expect(s.justStarted(from: asr.addingTimeInterval(-1), to: asr)?.prayer == .asr)
    #expect(s.justStarted(from: asr, to: asr.addingTimeInterval(1)) == nil)
    #expect(s.justStarted(from: asr.addingTimeInterval(-600), to: asr.addingTimeInterval(600)) == nil)
}

@Test func countdownPausesResumesAndFinishesOnce() {
    let t0 = date("2026-01-01T00:00:00Z")
    var c = Countdown(duration: 300)
    c.toggle(at: t0)
    #expect(c.remaining(at: t0 + 100) == 200)
    c.toggle(at: t0 + 100)
    #expect(c.remaining(at: t0 + 1000) == 200)
    c.toggle(at: t0 + 1000)
    #expect(c.finishIfDue(at: t0 + 1199) == false)
    #expect(c.finishIfDue(at: t0 + 1200) == true)
    #expect(c.finishIfDue(at: t0 + 1201) == false)
    #expect(c.state == .idle)
}

@Test func countdownFormat() {
    #expect(Countdown.format(65) == "1:05")
    #expect(Countdown.format(3661) == "1:01:01")
}

// Reference values from api.aladhan.com for the same coordinates and methods.
@Test func gulfReferenceTimes() {
    expect("makkah", "2026-12-23T10:00:00Z", ["5:33", "6:55", "12:20", "15:24", "17:45", "19:15"], within: 2)
    expect("kuwait", "2026-12-23T10:00:00Z", ["5:14", "6:39", "11:47", "14:36", "16:55", "18:18"], within: 2)
}
