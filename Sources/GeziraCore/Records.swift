import Foundation

/// A civil day as "yyyy-MM-dd", so records do not shift when the time zone changes.
public enum DayKey {
    public static let calendar: Calendar = {
        var c = Calendar(identifier: .gregorian)
        c.locale = Locale(identifier: "en_US_POSIX")
        return c
    }()
    public static func of(_ date: Date) -> String {
        let c = calendar.dateComponents([.year, .month, .day], from: date)
        return String(format: "%04d-%02d-%02d", c.year!, c.month!, c.day!)
    }
    public static func date(_ key: String) -> Date? {
        let p = key.split(separator: "-").compactMap { Int($0) }
        return p.count == 3 ? calendar.date(from: DateComponents(year: p[0], month: p[1], day: p[2], hour: 12)) : nil
    }
    /// The last `count` days, oldest first, ending with `date`.
    public static func last(_ count: Int, endingAt date: Date) -> [String] {
        (0..<count).reversed().map { of(calendar.date(byAdding: .day, value: -$0, to: date)!) }
    }
}

public struct TaskItem: Codable, Identifiable, Equatable, Sendable {
    public var id = UUID()
    public var title: String
    public var day: String
    /// Minutes after midnight. An end before the start means it runs past midnight.
    public var start: Int?
    public var end: Int?
    public var isDone = false

    public init(title: String, day: String, start: Int? = nil, end: Int? = nil, isDone: Bool = false) {
        self.title = title; self.day = day; self.start = start; self.end = end; self.isDone = isDone
    }

    public func isActive(on today: String, minute: Int) -> Bool {
        guard !isDone, let start, let end else { return false }
        if end > start { return day == today && minute >= start && minute < end }
        if day == today { return minute >= start }
        guard let d = DayKey.date(day), let next = DayKey.calendar.date(byAdding: .day, value: 1, to: d) else { return false }
        return DayKey.of(next) == today && minute < end
    }
}

public struct Habit: Codable, Identifiable, Equatable, Sendable {
    public var id = UUID()
    public var name: String
    public var symbol: String
    public var color: UInt32
    public var target: Int
    public init(name: String, symbol: String, color: UInt32, target: Int) {
        self.name = name; self.symbol = symbol; self.color = color; self.target = max(1, target)
    }
}

public struct Dhikr: Codable, Identifiable, Equatable, Sendable {
    public var id = UUID()
    public var text: String
    public var count: Int
    public var isEnabled: Bool
    public init(_ text: String, _ count: Int, _ isEnabled: Bool) { self.text = text; self.count = count; self.isEnabled = isEnabled }

    public static let defaults = [
        Dhikr("سبحان الله", 33, true), Dhikr("الحمد لله", 33, true), Dhikr("الله أكبر", 34, true),
        Dhikr("لا إله إلا الله", 10, false), Dhikr("اللهم صلِّ على سيدنا محمد", 10, false),
        Dhikr("لا حول ولا قوة إلا بالله", 10, false), Dhikr("أستغفر الله", 10, false),
    ]
}

public struct ExtraWorship: Codable, Identifiable, Equatable, Sendable {
    public var id: String
    public var name: String
    public init(id: String = UUID().uuidString, name: String) { self.id = id; self.name = name }
}

public struct FocusDay: Codable, Equatable, Sendable {
    public var minutes = 0
    public var sessions = 0
    public init(minutes: Int = 0, sessions: Int = 0) { self.minutes = minutes; self.sessions = sessions }
}

/// The confirmed sunnah prayers around each obligatory prayer: 12 rak'as a day.
public struct Sunnah: Identifiable, Equatable, Sendable {
    public let id: String
    public let prayer: Prayer
    public let rakaas: Int
    public let name: String
    public static let all = [
        Sunnah(id: "sunnah.fajr", prayer: .fajr, rakaas: 2, name: "ركعتين قبل الفجر"),
        Sunnah(id: "sunnah.dhuhr.before", prayer: .dhuhr, rakaas: 4, name: "أربع ركعات قبل الظهر"),
        Sunnah(id: "sunnah.dhuhr.after", prayer: .dhuhr, rakaas: 2, name: "ركعتين بعد الظهر"),
        Sunnah(id: "sunnah.maghrib", prayer: .maghrib, rakaas: 2, name: "ركعتين بعد المغرب"),
        Sunnah(id: "sunnah.isha", prayer: .isha, rakaas: 2, name: "ركعتين بعد العشاء"),
    ]
}

extension Prayer {
    public static let obligatory: [Prayer] = [.fajr, .dhuhr, .asr, .maghrib, .isha]
    public var recordID: String { "prayer.\(rawValue)" }
}

/// Everything the user records. Saved as one JSON file.
public struct Records: Codable, Equatable, Sendable {
    public static let duha = "duha"

    public var tasks: [TaskItem] = []
    public var habits: [Habit] = [
        Habit(name: "اشرب مية", symbol: "drop.fill", color: 0x3E8BFF, target: 8),
        Habit(name: "رياضة", symbol: "figure.run", color: 0xF2A33A, target: 1),
        Habit(name: "قراية", symbol: "book.fill", color: 0xB56CFF, target: 1),
    ]
    public var habitLog: [String: [String: Int]] = [:]
    public var worshipLog: [String: Set<String>] = [:]
    public var extras: [ExtraWorship] = [
        ExtraWorship(id: "wird", name: "ورد قرآن"), ExtraWorship(id: "morning", name: "أذكار الصباح"),
        ExtraWorship(id: "evening", name: "أذكار المساء"),
    ]
    public var adhkar = Dhikr.defaults
    public var tasbeehLog: [String: Int] = [:]
    /// How often each dhikr of a set was said on `dhikrDay`. Only the last day is kept.
    public var dhikrDay = ""
    public var dhikrCounts: [String: [Int]] = [:]
    public var focusLog: [String: FocusDay] = [:]
    /// Best result per game.
    public var gameBest: [String: Int] = [:]

    public init() {}

    // MARK: Tasks

    /// Today's list plus unfinished ones carried over from earlier days, timed ones first.
    public func tasks(for day: String) -> [TaskItem] {
        tasks.filter { $0.day == day || ($0.day < day && !$0.isDone) }
            .sorted { ($0.isDone ? 1 : 0, $0.start ?? 9999) < ($1.isDone ? 1 : 0, $1.start ?? 9999) }
    }

    public func taskProgress(_ day: String) -> Double {
        let list = tasks.filter { $0.day == day }
        return list.isEmpty ? 0 : Double(list.filter(\.isDone).count) / Double(list.count)
    }

    // MARK: Habits

    public func habitCount(_ h: Habit, _ day: String) -> Int { habitLog[day]?[h.id.uuidString] ?? 0 }
    public func habitProgress(_ h: Habit, _ day: String) -> Double { min(1, Double(habitCount(h, day)) / Double(h.target)) }

    /// Adds one; a tap on a finished habit starts it over.
    public mutating func tapHabit(_ h: Habit, _ day: String) {
        let n = habitCount(h, day)
        habitLog[day, default: [:]][h.id.uuidString] = n >= h.target ? 0 : n + 1
    }

    /// Consecutive finished days. Today only counts once finished, and does not break the streak before that.
    public func habitStreak(_ h: Habit, today: Date) -> Int {
        streak(today: today) { habitProgress(h, $0) >= 1 }
    }

    // MARK: Worship

    public func isDone(_ id: String, _ day: String) -> Bool { worshipLog[day]?.contains(id) ?? false }

    public mutating func toggleWorship(_ id: String, _ day: String) {
        if worshipLog[day, default: []].remove(id) == nil { worshipLog[day, default: []].insert(id) }
        if worshipLog[day]!.isEmpty { worshipLog[day] = nil }
    }

    public func prayersDone(_ day: String) -> Int { Prayer.obligatory.filter { isDone($0.recordID, day) }.count }
    public func extrasDone(_ day: String) -> Int { (worshipLog[day]?.filter { !$0.hasPrefix("prayer.") }.count) ?? 0 }
    public func sunnahRakaas(_ day: String) -> Int { Sunnah.all.filter { isDone($0.id, day) }.reduce(0) { $0 + $1.rakaas } }
    public func worshipProgress(_ day: String) -> Double { Double(prayersDone(day)) / 5 }
    public func prayerStreak(today: Date) -> Int { streak(today: today) { prayersDone($0) == 5 } }

    // MARK: Adhkar of the day

    public func dhikrCount(_ key: String, _ index: Int, _ day: String) -> Int {
        guard dhikrDay == day, let c = dhikrCounts[key], c.indices.contains(index) else { return 0 }
        return c[index]
    }
    /// The first dhikr of the set still to be said; nil when it is finished.
    public func nextDhikr(_ key: String, _ set: [SetDhikr], _ day: String) -> Int? {
        set.indices.first { dhikrCount(key, $0, day) < set[$0].times }
    }
    public mutating func sayDhikr(_ key: String, _ index: Int, _ set: [SetDhikr], _ day: String) {
        guard set.indices.contains(index), dhikrCount(key, index, day) < set[index].times else { return }
        if dhikrDay != day { dhikrDay = day; dhikrCounts = [:] }
        var c = dhikrCounts[key] ?? []
        c += Array(repeating: 0, count: max(0, set.count - c.count))
        c[index] += 1
        dhikrCounts[key] = c
    }
    public mutating func restartDhikr(_ key: String) { dhikrCounts[key] = nil }

    // MARK: Shared

    private func streak(today: Date, _ done: (String) -> Bool) -> Int {
        var n = done(DayKey.of(today)) ? 1 : 0
        var d = today
        while let p = DayKey.calendar.date(byAdding: .day, value: -1, to: d), done(DayKey.of(p)) { n += 1; d = p }
        return n
    }

    /// First day with any record, for "since the beginning".
    public var firstDay: String? {
        (Array(worshipLog.keys) + habitLog.keys + focusLog.keys + tasks.map(\.day)).min()
    }
}

public enum LenientJSON {
    /// Decodes saved data over defaults, so a field added in a newer version does not discard the file.
    public static func decode<T: Codable>(_ data: Data, over defaults: T) throws -> T {
        let base = try JSONSerialization.jsonObject(with: JSONEncoder().encode(defaults)) as? [String: Any] ?? [:]
        guard let saved = try JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            throw CocoaError(.fileReadCorruptFile)
        }
        let merged = base.merging(saved) { _, s in s }
        return try JSONDecoder().decode(T.self, from: JSONSerialization.data(withJSONObject: merged))
    }
}
