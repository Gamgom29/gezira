import Foundation

/// Where the sun (or, at night, the moon) is on the line under the notch.
public struct Horizon: Equatable, Sendable {
    public struct Mark: Equatable, Sendable {
        public let prayer: Prayer
        public let at: Double
    }

    public let isNight: Bool
    /// 0 at Fajr and 1 at Isha by day; 0 at Isha and 1 at Fajr by night.
    public let progress: Double
    /// 0 on the horizon or below it, 1 at the highest point.
    public let altitude: Double
    /// Where each part of the day starts on the line.
    public let marks: [Mark]

    public init(now: Date, schedule: PrayerSchedule) {
        let day = schedule.today, fajr = day[.fajr], isha = day[.isha]
        isNight = now < fajr || now >= isha
        // Steps of 1/500 are under half a point, so the line is redrawn every few minutes and not every second.
        func step(_ v: Double) -> Double { (min(1, max(0, v)) * 500).rounded() / 500 }
        if isNight {
            // Before Fajr the night began yesterday, at nearly the same time as today's Isha.
            let start = now < fajr ? isha.addingTimeInterval(-86400) : isha
            let end = now < fajr ? fajr : schedule.tomorrow[.fajr]
            progress = step(now.timeIntervalSince(start) / end.timeIntervalSince(start))
            altitude = max(0, sin(.pi * progress))
            marks = [Mark(prayer: .isha, at: 0), Mark(prayer: .fajr, at: 1)]
        } else {
            let length = isha.timeIntervalSince(fajr)
            progress = step(now.timeIntervalSince(fajr) / length)
            let up = now.timeIntervalSince(day[.sunrise]) / day[.maghrib].timeIntervalSince(day[.sunrise])
            altitude = step(sin(.pi * min(1, max(0, up))))
            marks = day.moments.map { Mark(prayer: $0.prayer, at: $0.date.timeIntervalSince(fajr) / length) }
        }
    }
}

extension PrayerSchedule {
    /// True for a minute from the call to prayer.
    public func isCalling(at now: Date) -> Bool {
        today.moments.contains { $0.prayer != .sunrise && (0..<60).contains(now.timeIntervalSince($0.date)) }
    }
}
