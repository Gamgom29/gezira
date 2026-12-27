import Foundation

/// A date in the Umm al-Qura calendar, moved by the days the local sighting of the moon differs from it.
public struct HijriDay: Equatable, Sendable {
    public let year, month, day: Int
    public var isRamadan: Bool { month == 9 }

    public init(year: Int, month: Int, day: Int) { self.year = year; self.month = month; self.day = day }

    public init(_ date: Date, timeZone: TimeZone, shift: Int = 0) {
        var c = Calendar(identifier: .islamicUmmAlQura)
        c.timeZone = timeZone
        let d = c.dateComponents([.year, .month, .day], from: Self.shifted(date, by: shift, timeZone))
        self.init(year: d.year!, month: d.month!, day: d.day!)
    }

    /// The date to give an Umm al-Qura formatter. With a shift of 1 every month starts a day later.
    public static func shifted(_ date: Date, by shift: Int, _ timeZone: TimeZone = .current) -> Date {
        guard shift != 0 else { return date }
        var c = Calendar(identifier: .gregorian)
        c.timeZone = timeZone
        return c.date(byAdding: .day, value: -shift, to: date)!
    }
}

/// What a moment of Ramadan is waiting for: Maghrib by day, Fajr by night.
/// It starts at the Maghrib before the first day and ends at the Maghrib of the last.
public struct Fast: Equatable, Sendable {
    public enum Phase: Sendable { case fasting, suhoor }
    public let phase: Phase
    /// The iftar, or the end of suhoor.
    public let end: Date
    /// The day of Ramadan being fasted, or the one the suhoor is for.
    public let day: Int

    public init?(now: Date, schedule: PrayerSchedule) {
        let today = schedule.today, tomorrow = schedule.tomorrow
        if now >= today[.maghrib] {
            guard tomorrow.hijri.isRamadan else { return nil }
            (phase, end, day) = (.suhoor, tomorrow[.fajr], tomorrow.hijri.day)
        } else {
            guard today.hijri.isRamadan else { return nil }
            day = today.hijri.day
            (phase, end) = now < today[.fajr] ? (.suhoor, today[.fajr]) : (.fasting, today[.maghrib])
        }
    }

    public func remaining(at now: Date) -> TimeInterval { max(0, end.timeIntervalSince(now)) }

    /// Hours and minutes, or minutes alone in the last hour.
    public func remainingText(at now: Date) -> String {
        let m = Int((remaining(at: now) / 60).rounded(.up))
        return m < 60 ? "\(m)د" : String(format: "%d:%02d", m / 60, m % 60)
    }
}
