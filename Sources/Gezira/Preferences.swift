import Foundation
import GeziraCore

enum Look: String, Codable, CaseIterable {
    case sky, black, white, glass
    var name: String { switch self { case .sky: "السما"; case .black: "أسود"; case .white: "أبيض"; case .glass: "جلاس" } }
}

enum ClockStyle: String, Codable, CaseIterable {
    case digits, stacked, analog, minimal, numbered, ring, spoken, flip, bigDate, hijri, terminal
    var name: String {
        switch self {
        case .digits: "أرقام"; case .stacked: "فوق بعض"; case .analog: "عقارب"; case .minimal: "عقارب بسيطة"
        case .numbered: "عقارب بأرقام"; case .ring: "حلقة"; case .spoken: "بالكلام"; case .flip: "قلّاب"
        case .bigDate: "التاريخ كبير"; case .hijri: "هجري"; case .terminal: "تيرمنال"
        }
    }
}

enum ClockFont: String, Codable, CaseIterable {
    case standard, rounded, serif, mono
    var name: String { switch self { case .standard: "عادي"; case .rounded: "مدوّر"; case .serif: "كلاسيك"; case .mono: "ثابت" } }
}

enum ChartStyle: String, Codable, CaseIterable {
    case line, rings, bars
    var name: String { switch self { case .line: "خط بياني"; case .rings: "دواير"; case .bars: "عواميد" } }
}

enum HomeWidget: String, Codable, CaseIterable {
    case habits, tasks, worship, clock, music, reading
    var name: String {
        switch self { case .habits: "العادات"; case .tasks: "التاسكس"; case .worship: "الصلاة الجاية"; case .clock: "الساعة"; case .music: "الأغنية"; case .reading: "آية وحديث وأذكار" }
    }
}

struct Companion: Codable, Equatable {
    enum Motion: String, Codable, CaseIterable {
        case bounce, pulse, shake, heartbeat
        var name: String { switch self { case .bounce: "نط"; case .pulse: "نبض"; case .shake: "هزة"; case .heartbeat: "دقة قلب" } }
    }
    var isEnabled = true
    var symbol = "moon.stars.fill"
    var color: UInt32 = 0xFFD466
    var motion = Motion.bounce
    var minutes = 30

    static let symbols = ["moon.stars.fill", "sparkles", "heart.fill", "star.fill", "leaf.fill", "flame.fill", "drop.fill", "sun.max.fill",
                          "cloud.fill", "bolt.fill", "pawprint.fill", "cat.fill", "dog.fill", "bird.fill", "fish.fill", "tortoise.fill",
                          "hare.fill", "ladybug.fill", "face.smiling", "hands.clap.fill", "cup.and.saucer.fill", "book.fill", "crown.fill", "balloon.fill"]
    static let phrases = ["سبحان الله وبحمده", "صلِّ على النبي ﷺ", "أستغفر الله العظيم", "لا إله إلا الله وحده", "الحمد لله على كل حال",
                          "لا حول ولا قوة إلا بالله", "اللهم صلِّ وسلم على نبينا محمد ﷺ", "سبحان الله العظيم", "حسبي الله ونعم الوكيل"]
}

struct Preferences: Codable, Equatable {
    var cityID = "cairo"
    var look = Look.sky
    /// Version 0.5 brought the sky. Files from before it move to it once.
    var hasMetTheSky = false
    /// The line of sky under the notch.
    var horizon = true
    var clockStyle = ClockStyle.digits
    var clockFont = ClockFont.standard
    /// 0 follows the colour of the sky.
    var clockColor: UInt32 = 0
    var chartStyle = ChartStyle.line
    var hiddenWidgets: Set<HomeWidget> = []
    /// Ramadan comes and goes by itself with the Hijri date.
    var ramadan = true
    /// Days the local sighting of the moon is after the Umm al-Qura calendar.
    var hijriShift = 0
    var shortcut = Shortcut()
    var showsReminders = false
    /// Kept as the hidden ones, so that a new list shows by itself.
    var hiddenReminderLists: Set<String> = []
    /// Where new tasks go: a reminders list, or here when empty.
    var newTaskList = ""
    /// AI apps on this Mac may use the island.
    var mcp = false
    var prayerAlerts = true
    var taskAlerts = true
    var eventAlerts = true
    var batteryAlerts = true
    var headphoneAlerts = true
    var airDropAlerts = false
    var keepsClipboard = true
    var cleansLinks = true
    var companion = Companion()
    var focus = FocusConfig()
    var channels = YouTubeChannel.defaults
    var station = 0
    var radioVolume = 0.7
    var youtubeWidth: CGFloat = 1040
    var youtubeHeight: CGFloat = 520
}

/// Loads and saves one Codable value as JSON in Application Support/Gezira.
struct JSONFile<Value: Codable> {
    let url: URL

    static var folder: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("Gezira")
    }

    init(_ name: String, in folder: URL = JSONFile.folder) { url = folder.appendingPathComponent(name) }

    func load(defaults: Value) -> Value {
        guard let data = try? Data(contentsOf: url) else { return defaults }
        do { return try LenientJSON.decode(data, over: defaults) } catch {
            // Never overwrite the user's history because it could not be read.
            let backup = url.deletingPathExtension().appendingPathExtension("unreadable-\(Int(Date().timeIntervalSince1970)).json")
            try? FileManager.default.moveItem(at: url, to: backup)
            NSLog("Gezira: \(url.lastPathComponent) unreadable, kept as \(backup.lastPathComponent): \(error)")
            return defaults
        }
    }

    func save(_ value: Value) {
        do {
            try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
            let e = JSONEncoder()
            e.outputFormatting = [.sortedKeys]
            try e.encode(value).write(to: url, options: .atomic)
        } catch { NSLog("Gezira: saving \(url.lastPathComponent) failed: \(error)") }
    }
}
