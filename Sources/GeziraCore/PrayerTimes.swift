import Foundation

public enum Prayer: Int, CaseIterable, Sendable {
    case fajr, sunrise, dhuhr, asr, maghrib, isha

    public var name: String {
        switch self {
        case .fajr: "الفجر"
        case .sunrise: "الشروق"
        case .dhuhr: "الظهر"
        case .asr: "العصر"
        case .maghrib: "المغرب"
        case .isha: "العشاء"
        }
    }
}

public struct PrayerMoment: Equatable, Sendable {
    public let prayer: Prayer
    public let date: Date
    public let isFriday: Bool
    public var name: String { prayer == .dhuhr && isFriday ? "الجمعة" : prayer.name }
}

/// Prayer times for one civil day in a city, from the sun's position. Works offline.
public struct PrayerDay: Equatable, Sendable {
    public let moments: [PrayerMoment]
    public let hijri: HijriDay

    public subscript(_ p: Prayer) -> Date { moments[p.rawValue].date }

    public init(date: Date, city: City, hijriShift: Int = 0) {
        hijri = HijriDay(date, timeZone: city.timeZone, shift: hijriShift)
        var local = Calendar(identifier: .gregorian)
        local.timeZone = city.timeZone
        var utc = Calendar(identifier: .gregorian)
        utc.timeZone = TimeZone(secondsFromGMT: 0)!
        let midnightUTC = utc.date(from: local.dateComponents([.year, .month, .day], from: date))!

        // Sun position at local solar noon.
        let d = midnightUTC.timeIntervalSince1970 / 86400 + 2440587.5 + 0.5 - city.longitude / 360 - 2451545
        let g = rad(357.529 + 0.98560028 * d)
        let q = 280.459 + 0.98564736 * d
        let l = rad(q + 1.915 * sin(g) + 0.020 * sin(2 * g))
        let e = rad(23.439 - 0.00000036 * d)
        let ascension = deg(atan2(cos(e) * sin(l), cos(l)))
        let decl = asin(sin(e) * sin(l))
        let equation = (q - ascension).remainder(dividingBy: 360) / 15
        let lat = rad(city.latitude)

        /// Hours between solar noon and the sun reaching `altitude` degrees.
        func hours(altitude: Double) -> Double {
            let c = (sin(rad(altitude)) - sin(lat) * sin(decl)) / (cos(lat) * cos(decl))
            return deg(acos(min(1, max(-1, c)))) / 15
        }

        let noon = 12 - city.longitude / 15 - equation
        let asrAltitude = deg(atan(1 / (1 + tan(abs(lat - decl)))))
        let maghrib = noon + hours(altitude: -0.833)
        let isha: Double
        switch city.method.isha {
        case .angle(let a):
            isha = noon + hours(altitude: -a)
        case .minutesAfterMaghrib(let normal, let ramadan):
            isha = maghrib + Double(hijri.isRamadan ? ramadan : normal) / 60
        }

        let hoursUTC = [noon - hours(altitude: -city.method.fajrAngle), noon - hours(altitude: -0.833),
                        noon, noon + hours(altitude: asrAltitude), maghrib, isha]
        let friday = local.component(.weekday, from: date) == 6
        moments = zip(Prayer.allCases, hoursUTC).map { prayer, h in
            PrayerMoment(prayer: prayer,
                         date: midnightUTC.addingTimeInterval((h * 60).rounded() * 60),
                         isFriday: friday)
        }
    }
}

public struct PrayerSchedule: Equatable, Sendable {
    public let today: PrayerDay
    public let tomorrow: PrayerDay

    public init(now: Date, city: City, hijriShift: Int = 0) {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = city.timeZone
        today = PrayerDay(date: now, city: city, hijriShift: hijriShift)
        tomorrow = PrayerDay(date: cal.date(byAdding: .day, value: 1, to: now)!, city: city, hijriShift: hijriShift)
    }

    /// Next prayer to pray; sunrise is not a prayer so it is skipped.
    public func next(after now: Date) -> PrayerMoment {
        (today.moments + tomorrow.moments).first { $0.prayer != .sunrise && $0.date > now }!
    }

    /// The part of the day we are in; before Fajr it is still Isha.
    public func period(at now: Date) -> Prayer {
        today.moments.last { $0.date <= now }?.prayer ?? .isha
    }

    /// A prayer whose time came in (previous, now]. Old ones, e.g. after sleep, are dropped.
    public func justStarted(from previous: Date, to now: Date, freshness: TimeInterval = 120) -> PrayerMoment? {
        today.moments.last {
            $0.prayer != .sunrise && $0.date > previous && $0.date <= now && now.timeIntervalSince($0.date) < freshness
        }
    }
}

private func rad(_ d: Double) -> Double { d * .pi / 180 }
private func deg(_ r: Double) -> Double { r * 180 / .pi }
