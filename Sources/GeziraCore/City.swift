import Foundation

public struct CalculationMethod: Equatable, Sendable {
    public enum Isha: Equatable, Sendable {
        case angle(Double)
        /// Umm al-Qura: fixed minutes after Maghrib (longer in Ramadan).
        case minutesAfterMaghrib(Int, ramadan: Int)
    }
    public let fajrAngle: Double
    public let isha: Isha

    public static let egypt = Self(fajrAngle: 19.5, isha: .angle(17.5))
    public static let ummAlQura = Self(fajrAngle: 18.5, isha: .minutesAfterMaghrib(90, ramadan: 120))
    public static let kuwait = Self(fajrAngle: 18, isha: .angle(17.5))
    public static let gulf = Self(fajrAngle: 18.2, isha: .angle(18.2))
    public static let jordan = Self(fajrAngle: 18, isha: .angle(18))
    public static let algeria = Self(fajrAngle: 18, isha: .angle(17))
    public static let morocco = Self(fajrAngle: 19, isha: .angle(17))
    public static let worldLeague = Self(fajrAngle: 18, isha: .angle(17))
}

public struct City: Identifiable, Equatable, Sendable {
    public let id: String
    public let name: String
    public let latitude: Double
    public let longitude: Double
    public let timeZoneID: String
    public let method: CalculationMethod

    public var timeZone: TimeZone { TimeZone(identifier: timeZoneID) ?? .current }

    init(_ id: String, _ name: String, _ lat: Double, _ lng: Double, _ tz: String, _ method: CalculationMethod) {
        self.id = id; self.name = name; latitude = lat; longitude = lng; timeZoneID = tz; self.method = method
    }

    public static let all: [City] = [
        City("cairo", "القاهرة", 30.0444, 31.2357, "Africa/Cairo", .egypt),
        City("alexandria", "الإسكندرية", 31.2001, 29.9187, "Africa/Cairo", .egypt),
        City("mansoura", "المنصورة", 31.0409, 31.3785, "Africa/Cairo", .egypt),
        City("tanta", "طنطا", 30.7865, 31.0004, "Africa/Cairo", .egypt),
        City("portsaid", "بورسعيد", 31.2653, 32.3019, "Africa/Cairo", .egypt),
        City("suez", "السويس", 29.9668, 32.5498, "Africa/Cairo", .egypt),
        City("assiut", "أسيوط", 27.1809, 31.1837, "Africa/Cairo", .egypt),
        City("luxor", "الأقصر", 25.6872, 32.6396, "Africa/Cairo", .egypt),
        City("aswan", "أسوان", 24.0889, 32.8998, "Africa/Cairo", .egypt),
        City("makkah", "مكة", 21.4225, 39.8262, "Asia/Riyadh", .ummAlQura),
        City("madinah", "المدينة", 24.4672, 39.6111, "Asia/Riyadh", .ummAlQura),
        City("riyadh", "الرياض", 24.7136, 46.6753, "Asia/Riyadh", .ummAlQura),
        City("jeddah", "جدة", 21.4858, 39.1925, "Asia/Riyadh", .ummAlQura),
        City("kuwait", "الكويت", 29.3759, 47.9774, "Asia/Kuwait", .kuwait),
        City("dubai", "دبي", 25.2048, 55.2708, "Asia/Dubai", .gulf),
        City("amman", "عمّان", 31.9539, 35.9106, "Asia/Amman", .jordan),
        City("jerusalem", "القدس", 31.7683, 35.2137, "Asia/Jerusalem", .jordan),
        City("algiers", "الجزائر", 36.7538, 3.0588, "Africa/Algiers", .algeria),
        City("casablanca", "الدار البيضاء", 33.5731, -7.5898, "Africa/Casablanca", .morocco),
        City("istanbul", "إسطنبول", 41.0082, 28.9784, "Europe/Istanbul", .worldLeague),
    ]

    public static func find(_ id: String?) -> City { all.first { $0.id == id } ?? all[0] }
}
