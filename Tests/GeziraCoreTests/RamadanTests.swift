import Foundation
import Testing
@testable import GeziraCore

/// Ramadan 1448 is 8 February to 8 March 2027 in the Umm al-Qura calendar.
struct RamadanTests {
    let cairo = City.find("cairo")
    private func at(_ s: String) -> Date { ISO8601DateFormatter().date(from: s)! }
    /// Times are in Cairo, two hours ahead of UTC all through the month.
    private func fast(_ local: String, shift: Int = 0) -> Fast? {
        let now = at(local + ":00+02:00")
        return Fast(now: now, schedule: PrayerSchedule(now: now, city: cairo, hijriShift: shift))
    }

    @Test func theDayKnowsItsHijriDate() {
        func hijri(_ s: String, _ shift: Int = 0) -> HijriDay { PrayerDay(date: at(s), city: cairo, hijriShift: shift).hijri }
        #expect(hijri("2027-02-07T10:00:00Z") == HijriDay(year: 1448, month: 8, day: 29) || hijri("2027-02-07T10:00:00Z") == HijriDay(year: 1448, month: 8, day: 30))
        #expect(hijri("2027-02-08T10:00:00Z") == HijriDay(year: 1448, month: 9, day: 1))
        #expect(hijri("2027-02-09T10:00:00Z", 1) == HijriDay(year: 1448, month: 9, day: 1))
        #expect(hijri("2027-02-07T10:00:00Z", -1) == HijriDay(year: 1448, month: 9, day: 1))
    }

    @Test func nothingShowsOutsideRamadan() {
        #expect(fast("2026-12-27T13:00") == nil)
        #expect(fast("2027-02-07T03:00") == nil)
        #expect(fast("2027-02-07T13:00") == nil)
    }

    @Test func suhoorStartsTheNightBeforeTheFirstDay() {
        let f = fast("2027-02-07T21:00")!
        #expect(f.phase == .suhoor && f.day == 1)
        #expect(f.end == PrayerDay(date: at("2027-02-08T10:00:00Z"), city: cairo)[.fajr])
        #expect(fast("2027-02-08T02:00")! == f)
    }

    @Test func fastingRunsFromFajrToMaghrib() {
        let day = PrayerDay(date: at("2027-02-10T10:00:00Z"), city: cairo), s = PrayerSchedule(now: day[.dhuhr], city: cairo)
        #expect(Fast(now: day[.fajr].addingTimeInterval(-1), schedule: s)?.phase == .suhoor)
        let f = Fast(now: day[.fajr], schedule: s)!
        #expect(f.phase == .fasting && f.day == 3 && f.end == day[.maghrib])
        #expect(Fast(now: day[.maghrib].addingTimeInterval(-1), schedule: s)?.phase == .fasting)
        #expect(Fast(now: day[.maghrib], schedule: s)?.phase == .suhoor)
    }

    @Test func itEndsWithTheLastMaghrib() {
        #expect(fast("2027-03-08T15:00")?.phase == .fasting)
        #expect(fast("2027-03-08T21:00") == nil)
        #expect(fast("2027-03-09T13:00") == nil)
    }

    @Test func theSightingCanMoveIt() {
        #expect(fast("2027-02-08T13:00", shift: 1) == nil)
        #expect(fast("2027-02-08T21:00", shift: 1)?.day == 1)
        #expect(fast("2027-02-07T13:00", shift: -1)?.phase == .fasting)
    }

    @Test func remainingTimeIsShort() {
        let f = fast("2027-02-10T13:00")!
        #expect(f.remainingText(at: f.end.addingTimeInterval(-134 * 60)) == "2:14")
        #expect(f.remainingText(at: f.end.addingTimeInterval(-60 * 60)) == "1:00")
        #expect(f.remainingText(at: f.end.addingTimeInterval(-14 * 60 + 20)) == "14د")
    }

    @Test func itsHadithsAreFromTheSource() {
        let r = Readings.all, date = at("2027-02-10T10:00:00Z")
        let month = (1...30).map { r.hadith(on: date, ramadanDay: $0) }
        #expect(Set(month.map(\.id)).count >= 25)
        #expect(Set(month[0..<19].map(\.id)).isDisjoint(with: month[19...].map(\.id)))
        #expect(r.hadith(on: date, ramadanDay: nil) == r.hadith(on: date))
        #expect(month.allSatisfy { $0.grade.hasPrefix("صحيح") || $0.grade.hasPrefix("حسن") })
        #expect(r.hadith(r.iftar.hadith)!.text.contains(r.iftar.text) && r.iftar.text.hasPrefix("ذ"))
    }
}
