import Foundation

/// A verse with its meaning from التفسير الميسر, as QuranEnc.com publishes them.
public struct Verse: Codable, Equatable, Sendable {
    public let sura: Int
    public let aya: Int
    public let text: String
    public let meaning: String
    public var reference: String { "سورة \(Self.suras[sura - 1])، آية \(aya)" }
    public var link: URL { URL(string: "https://quranenc.com/ar/browse/arabic_moyassar/\(sura)")! }

    static let suras = """
        الفاتحة البقرة آل_عمران النساء المائدة الأنعام الأعراف الأنفال التوبة يونس هود يوسف الرعد إبراهيم الحجر النحل الإسراء الكهف مريم طه الأنبياء الحج المؤمنون النور \
        الفرقان الشعراء النمل القصص العنكبوت الروم لقمان السجدة الأحزاب سبأ فاطر يس الصافات ص الزمر غافر فصلت الشورى الزخرف الدخان الجاثية الأحقاف محمد الفتح الحجرات ق \
        الذاريات الطور النجم القمر الرحمن الواقعة الحديد المجادلة الحشر الممتحنة الصف الجمعة المنافقون التغابن الطلاق التحريم الملك القلم الحاقة المعارج نوح الجن المزمل المدثر \
        القيامة الإنسان المرسلات النبأ النازعات عبس التكوير الانفطار المطففين الانشقاق البروج الطارق الأعلى الغاشية الفجر البلد الشمس الليل الضحى الشرح التين العلق القدر البينة \
        الزلزلة العاديات القارعة التكاثر العصر الهمزة الفيل قريش الماعون الكوثر الكافرون النصر المسد الإخلاص الفلق الناس
        """.split(separator: " ").map { $0.replacingOccurrences(of: "_", with: " ") }
}

/// A hadith with its explanation, as HadeethEnc.com publishes them.
public struct Hadith: Codable, Equatable, Identifiable, Sendable {
    public let id: Int
    /// The short form the source gives it.
    public let title: String
    public let text: String
    public let from: String
    public let grade: String
    public let explanation: String
    public var link: URL { URL(string: "https://hadeethenc.com/ar/browse/hadith/\(id)")! }
}

public struct SetDhikr: Codable, Equatable, Sendable {
    public let text: String
    public let times: Int
    /// The hadith it comes from.
    public let hadith: Int
    public let isQuran: Bool
}

public enum DhikrSet: String, CaseIterable, Sendable {
    case morning, evening, prayer
    public var name: String { switch self { case .morning: "أذكار الصباح"; case .evening: "أذكار المساء"; case .prayer: "أذكار بعد الصلاة" } }

    /// What its progress is saved under: once a day, or once for each prayer.
    public func key(at now: Date, _ day: PrayerDay) -> String {
        self == .prayer ? "prayer.\(Self.lastPrayer(at: now, day)?.prayer.rawValue ?? Prayer.isha.rawValue)" : rawValue
    }

    /// The adhkar of this moment: after a prayer for a while, else the morning's until Dhuhr or the evening's from Asr to Isha.
    public static func due(at now: Date, _ day: PrayerDay, isDone: (DhikrSet) -> Bool) -> DhikrSet? {
        if let p = lastPrayer(at: now, day) {
            // Time to pray first; the Friday prayer takes longer.
            let start: TimeInterval = (p.isFriday && p.prayer == .dhuhr ? 35 : 10) * 60
            if (start..<start + 35 * 60).contains(now.timeIntervalSince(p.date)), !isDone(.prayer) { return .prayer }
        }
        if now >= day[.fajr], now < day[.dhuhr], !isDone(.morning) { return .morning }
        if now >= day[.asr], now < day[.isha], !isDone(.evening) { return .evening }
        return nil
    }

    private static func lastPrayer(at now: Date, _ day: PrayerDay) -> PrayerMoment? {
        day.moments.last { $0.prayer != .sunrise && $0.date <= now }
    }
}

public struct Readings: Decodable, Sendable {
    public let tafsirVersion: String
    /// The day the texts were taken from the sources, yyyy-MM-dd.
    public let fetched: String
    public let verses: [Verse]
    public let hadiths: [Hadith]
    /// The hadiths that take turns as the hadith of the day.
    public let daily: [Int]
    /// In Ramadan: about fasting and its nights, then about the last ten nights.
    let ramadan: [Int]
    let lastTen: [Int]
    /// Said when breaking the fast.
    public let iftar: SetDhikr
    private let sets: [String: [SetDhikr]]

    public static let all: Readings = try! JSONDecoder().decode(Readings.self, from: Data(readingsJSON.utf8))

    public subscript(_ set: DhikrSet) -> [SetDhikr] { sets[set.rawValue] ?? [] }
    public func hadith(_ id: Int) -> Hadith? { hadiths.first { $0.id == id } }

    public func verse(on date: Date) -> Verse { verses[Self.number(date) % verses.count] }
    public func hadith(on date: Date) -> Hadith { hadith(daily[Self.number(date) % daily.count])! }

    /// The last ten nights start on the evening of the 20th.
    public func hadith(on date: Date, ramadanDay: Int?) -> Hadith {
        guard let d = ramadanDay else { return hadith(on: date) }
        return hadith(d < 20 ? ramadan[(d - 1) % ramadan.count] : lastTen[(d - 20) % lastTen.count])!
    }

    private static func number(_ date: Date) -> Int {
        let c = DayKey.calendar
        return max(0, c.dateComponents([.day], from: c.date(from: DateComponents(year: 2026, month: 1, day: 1))!, to: c.startOfDay(for: date)).day!)
    }
}
