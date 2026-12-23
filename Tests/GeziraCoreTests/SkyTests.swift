import Foundation
import Testing
@testable import GeziraCore

struct SkyTests {
    let schedule = PrayerSchedule(now: Date(timeIntervalSince1970: 1_766_480_000), city: City.find("cairo"))

    @Test func nightHasStarsAndNoonDoesNot() {
        let d = schedule.today
        #expect(SkyColors(now: d[.fajr].addingTimeInterval(-3 * 3600), schedule: schedule).stars == 1)
        #expect(SkyColors(now: d[.isha].addingTimeInterval(3 * 3600), schedule: schedule).stars == 1)
        #expect(SkyColors(now: d[.dhuhr], schedule: schedule).stars == 0)
        #expect(SkyColors(now: d[.maghrib], schedule: schedule).low == RGB(0xDD7440))
    }

    /// The words sit in the upper two thirds of the sky and on the ground.
    @Test func whiteTextIsReadableAllDay() {
        let midnight = schedule.today[.fajr].addingTimeInterval(-5 * 3600)
        for minute in stride(from: 0, to: 1440, by: 5) {
            let s = SkyColors(now: midnight.addingTimeInterval(Double(minute) * 60), schedule: schedule)
            for back in [s.top, s.middle, s.ground] { #expect(back.contrast(with: RGB(0xFFFFFF)) >= 4.5, "minute \(minute)") }
        }
    }

    @Test func axisRunsRightToLeftAndBack() {
        let a = DayAxis(prayers: [313, 408, 714, 882, 1020, 1103], width: 1040)
        #expect(a.x(a.start) == 1004 && a.x(a.end) == 36)
        #expect(a.x(600) > a.x(700))
        #expect(abs(a.minute(at: a.x(777)) - 777) < 0.001)
        #expect(a.end == 1380)
        #expect(a.x(0) == 1004)
    }

    @Test func axisGrowsForEarlyAndLateTasks() {
        let a = DayAxis(prayers: [313, 1103], including: [120, 1430], width: 1040)
        #expect(a.start == 120 && a.end == 1430)
    }

    @Test func overlappingBlocksTakeSeparateRows() {
        #expect(rows(for: [0...10, 5...20, 30...40, 6...9], count: 2) == [0, 1, 0, nil])
    }
}
