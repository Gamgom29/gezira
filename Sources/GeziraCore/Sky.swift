import Foundation

public struct RGB: Equatable, Sendable {
    public let r, g, b: Double
    public init(r: Double, g: Double, b: Double) { self.r = r; self.g = g; self.b = b }
    public init(_ hex: UInt32) { self.init(r: Double(hex >> 16 & 255) / 255, g: Double(hex >> 8 & 255) / 255, b: Double(hex & 255) / 255) }
    public func mixed(with o: RGB, _ t: Double) -> RGB { RGB(r: r + (o.r - r) * t, g: g + (o.g - g) * t, b: b + (o.b - b) * t) }

    /// WCAG contrast.
    public func contrast(with o: RGB) -> Double {
        let a = luminance, b = o.luminance
        return (max(a, b) + 0.05) / (min(a, b) + 0.05)
    }
    private var luminance: Double {
        func f(_ v: Double) -> Double { v <= 0.04045 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4) }
        return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b)
    }
}

/// The colours of the sky at a moment, following the city's real prayer times.
public struct SkyColors: Equatable, Sendable {
    /// From the top of the sky down to the horizon.
    public let top, middle, low: RGB
    public let sun: RGB
    /// 0 by day, 1 at night.
    public let stars: Double
    public var ground: RGB { top.mixed(with: RGB(0), 0.55) }

    private static let night: [UInt32] = [0x060920, 0x10163A, 0x2A2C62, 0xCFC6FF]

    public init(now: Date, schedule: PrayerSchedule) {
        let d = schedule.today
        // Date, colours (top, middle, low, sun), stars.
        let keys: [(Date, [UInt32], Double)] = [
            (d[.fajr].addingTimeInterval(-45 * 60), Self.night, 1),
            (d[.fajr], [0x0B1233, 0x26356F, 0x6F679F, 0xB9C2FF], 0.8),
            (d[.sunrise], [0x143765, 0x4A6D9F, 0xC98662, 0xFFD9A0], 0),
            (d[.dhuhr], [0x0B3F7F, 0x1C65AD, 0x3D86C4, 0xFFE28A], 0),
            (d[.asr], [0x114275, 0x3578A8, 0x6F95AB, 0xFFCF6E], 0),
            (d[.maghrib].addingTimeInterval(-60 * 60), [0x1A3566, 0x4F6D95, 0xC08A5C, 0xFFB866], 0),
            (d[.maghrib], [0x1C1F52, 0x8C3F69, 0xDD7440, 0xFFA25E], 0.15),
            (d[.isha], [0x0A0C2B, 0x29215A, 0x5F3F86, 0xCBBCFF], 0.9),
            (d[.isha].addingTimeInterval(90 * 60), Self.night, 1),
        ]
        var from = keys[0], to = keys[0], t = 0.0
        if now >= keys.last!.0 { from = keys.last!; to = from }
        else if let i = keys.lastIndex(where: { $0.0 <= now }) {
            from = keys[i]; to = keys[i + 1]
            t = now.timeIntervalSince(from.0) / max(1, to.0.timeIntervalSince(from.0))
        }
        func c(_ i: Int) -> RGB { RGB(from.1[i]).mixed(with: RGB(to.1[i]), t) }
        top = c(0); middle = c(1); low = c(2); sun = c(3)
        stars = from.2 + (to.2 - from.2) * t
    }
}

/// The day laid out on the horizon, right to left like the text. Minutes count from midnight.
public struct DayAxis: Equatable, Sendable {
    public let start, end: Double
    public let width: Double
    public let margin: Double

    /// Covers at least a little before Fajr until 11 pm, and everything in `including`.
    public init(prayers: [Int], including: [Int] = [], width: Double, margin: Double = 36) {
        start = Double(max(0, min((prayers.min() ?? 300) - 28, including.min() ?? 1440)))
        end = Double(min(1440, max(1380, (prayers + including).max() ?? 0)))
        self.width = width
        self.margin = margin
    }

    public func x(_ minute: Double) -> Double {
        let f = (min(end, max(start, minute)) - start) / (end - start)
        return width - margin - f * (width - 2 * margin)
    }
    public func minute(at x: Double) -> Double {
        let f = (width - margin - x) / (width - 2 * margin)
        return start + min(1, max(0, f)) * (end - start)
    }
}

/// Puts blocks that overlap on separate rows. nil means no row had room.
public func rows(for spans: [ClosedRange<Double>], count: Int, gap: Double = 4) -> [Int?] {
    var taken = [[ClosedRange<Double>]](repeating: [], count: count)
    return spans.map { s in
        let room = (s.lowerBound - gap)...(s.upperBound + gap)
        guard let i = taken.firstIndex(where: { $0.allSatisfy { !$0.overlaps(room) } }) else { return nil }
        taken[i].append(s)
        return i
    }
}
