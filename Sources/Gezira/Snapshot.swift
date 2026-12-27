import AppKit
import GeziraCore
import SwiftUI

/// Sample data for previews and the self test. Nothing here is saved.
@MainActor
enum Sample {
    static let noon = Calendar.current.date(bySettingHour: 13, minute: 20, second: 0, of: Date())!

    static func model(_ change: (AppModel) -> Void = { _ in }) -> AppModel {
        let m = AppModel(now: noon, storage: nil)
        fill(m, noon)
        change(m)
        return m
    }

    static func fill(_ m: AppModel, _ date: Date) {
        let days = DayKey.last(30, endingAt: date), today = days.last!
        var r = Records()
        for (i, d) in days.enumerated() {
            for (j, h) in r.habits.enumerated() where (i * (j + 3)) % 4 != 0 { r.habitLog[d, default: [:]][h.id.uuidString] = d == today ? min(5, h.target) : h.target }
            for (j, p) in Prayer.obligatory.enumerated() where (d == today ? j < 2 : (i + j) % 7 != 0) { r.toggleWorship(p.recordID, d) }
            if i % 3 != 0 { r.toggleWorship("wird", d); r.toggleWorship("sunnah.fajr", d) }
            r.focusLog[d] = FocusDay(minutes: (i * 25) % 150, sessions: i % 6)
            r.tasks.append(TaskItem(title: "تاسك", day: d, isDone: i % 4 != 0 || d != today && i % 2 == 0))
        }
        r.tasks.removeAll { $0.day != today && !$0.isDone }
        r.tasks += [TaskItem(title: "مراجعة التصميم", day: today, start: 13 * 60, end: 14 * 60), TaskItem(title: "الجيم", day: today, start: 18 * 60, end: 19 * 60),
                    TaskItem(title: "اقرا 10 صفحات", day: today, start: 21 * 60, end: 21 * 60 + 30)]
        m.records = r
        m.battery.setPreview(77, charging: true)
    }

    /// Moves the model to a time on a day of Ramadan 1448.
    static func ramadan(_ m: AppModel, _ day: Int, alerts: Bool = false, _ time: (PrayerDay) -> Date) {
        let date = Calendar.current.date(from: DateComponents(year: 2027, month: 2, day: 7 + day, hour: 12))!
        let t = time(PrayerDay(date: date, city: m.city))
        m.prefs.prayerAlerts = false
        fill(m, t)
        m.tick(t.addingTimeInterval(-1))
        m.prefs.prayerAlerts = true
        if alerts || PrayerSchedule(now: t, city: m.city).isCalling(at: t) { m.tick(t) } else { m.prefs.prayerAlerts = false; m.tick(t) }
        // Rendered later than an alert lasts.
        if let a = m.alert { m.show(a, for: 600) }
    }

    static func reminders(_ m: AppModel) {
        let shop = Color(hex: 0xF2A33A), work = Color(hex: 0x3E8BFF)
        m.reminders.setPreview([(TaskItem(title: "كلّم المكتب", day: m.today, start: 15 * 60 + 30, end: 16 * 60), work), (TaskItem(title: "ادفع النت", day: m.today), shop)],
                               lists: [.init(id: "a", title: "الشغل", color: work, canAdd: true), .init(id: "b", title: "البيت", color: shop, canAdd: true)])
        m.prefs.showsReminders = true
    }

    static let track = MusicService.Track(player: .music, id: "1", title: "اسم أغنية للتجربة", artist: "اسم الفنان", duration: 254, position: 96, isPlaying: true, updated: noon)
    static let lyrics = Lyrics.parse("[00:80.0]سطر أول للتجربة\n[00:90.0]سطر تاني للتجربة\n[00:95.0]السطر الشغال دلوقتي\n[01:50.0]سطر جاي بعده\n[02:00.0]وسطر كمان")
}

/// Controls are drawn grey in a window that is not active.
private final class ActiveWindow: NSWindow {
    override var isKeyWindow: Bool { true }
    override var isMainWindow: Bool { true }
}

/// Development aid: GEZIRA_SNAPSHOT=<folder> renders every state with sample data to PNG files and exits.
@MainActor
enum Snapshot {
    static func render(to folder: URL) {
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let open: (Tab, @escaping (AppModel) -> Void) -> AppModel = { tab, f in Sample.model { $0.tab = tab; f($0); $0.isOpen = true } }
        var states: [(String, AppModel)] = [
            ("live-music", Sample.model { $0.music.setPreview(Sample.track, lyrics: []) }),
            ("live-radio", Sample.model { $0.radio.setPreview(.playing, station: Station.all[0]) }),
            ("live-timer", Sample.model { $0.countdown.toggle(at: Sample.noon) }),
            ("live-headphones", Sample.model { $0.headphones.setPreview(.init(name: "AirPods", battery: 82)) }),
            ("alert-prayer", Sample.model { $0.setPreview(alert: .init(symbol: "sunset.fill", title: "حان وقت المغرب", detail: "5:00 م"), files: []) }),
            ("alert-task", Sample.model { $0.setPreview(alert: .init(symbol: "checklist", title: "دلوقتي: مراجعة تصميم الريل الجديد", detail: "9:30–10:30 م", color: .task), files: []) }),
            ("alert-companion", Sample.model { $0.setPreview(alert: .init(symbol: "moon.stars.fill", title: "سبحان الله وبحمده", color: Color(hex: 0xFFD466), motion: .bounce), files: []) }),
            ("horizon-noon", Sample.model()),
            ("horizon-maghrib", Sample.model { m in m.tick(m.schedule.today[.maghrib].addingTimeInterval(-900)) }),
            ("horizon-night", Sample.model { m in m.tick(m.schedule.today[.isha].addingTimeInterval(4 * 3600)) }),
            ("horizon-call", Sample.model { m in m.prefs.prayerAlerts = false; m.tick(m.schedule.today[.maghrib].addingTimeInterval(5)) }),
            ("horizon-live", Sample.model { $0.countdown.toggle(at: Sample.noon) }),
            ("home-call", open(.home) { m in m.prefs.prayerAlerts = false; m.tick(m.schedule.today[.maghrib].addingTimeInterval(5)) }),
            ("home-night", open(.home) { m in m.tick(m.schedule.today[.isha].addingTimeInterval(3 * 3600)) }),
            ("home", open(.home) { $0.music.setPreview(Sample.track, lyrics: Sample.lyrics) }),
            ("home-white", open(.home) { $0.prefs.look = .white; $0.music.setPreview(Sample.track, lyrics: Sample.lyrics) }),
            ("home-glass", open(.home) { $0.prefs.look = .glass; $0.prefs.chartStyle = .bars; $0.prefs.clockStyle = .numbered }),
            ("home-empty", open(.home) { $0.records = Records(); $0.prefs.chartStyle = .rings }),
            ("home-black", open(.home) { $0.prefs.look = .black }),
            ("home-week", open(.home) { $0.showsWeek = true }),
            ("home-draft", open(.home) { $0.draft = TaskDraft(start: 15 * 60, end: 16 * 60 + 30) }),
            ("home-fajr", open(.home) { m in m.tick(m.schedule.today[.fajr].addingTimeInterval(1500)) }),
            ("home-morning", open(.home) { m in m.tick(m.schedule.today[.sunrise].addingTimeInterval(4500)) }),
            ("home-asr", open(.home) { m in m.tick(m.schedule.today[.asr].addingTimeInterval(4000)) }),
            ("read-daily", open(.home) { $0.read(.daily) }),
            ("read-morning", open(.home) { m in m.tick(m.schedule.today[.sunrise].addingTimeInterval(1800)); m.read(.adhkar(.morning)); m.say(.morning, 0); m.say(.morning, 1) }),
            ("read-prayer", open(.home) { m in m.read(.adhkar(.prayer)); for i in 0..<9 { for _ in 0..<Readings.all[.prayer][i].times { m.say(.prayer, i) } } }),
            ("read-white", open(.home) { m in m.prefs.look = .white; m.read(.adhkar(.evening)); for i in 0..<4 { for _ in 0..<3 { m.say(.evening, i) } } }),
            ("read-done", open(.home) { m in m.read(.adhkar(.evening)); for i in 0..<20 { for _ in 0..<3 where i < Readings.all[.evening].count { m.say(.evening, i) } } }),
            ("reminders", open(.home) { Sample.reminders($0) }),
            ("ramadan", open(.home) { m in Sample.ramadan(m, 9) { $0[.asr].addingTimeInterval(1500) } }),
            ("ramadan-iftar", open(.home) { m in Sample.ramadan(m, 9) { $0[.maghrib].addingTimeInterval(600) } }),
            ("ramadan-night", open(.home) { m in Sample.ramadan(m, 9) { $0[.isha].addingTimeInterval(7200) } }),
            ("ramadan-suhoor", open(.home) { m in Sample.ramadan(m, 9) { $0[.fajr].addingTimeInterval(-2400) } }),
            ("ramadan-white", open(.home) { m in m.prefs.look = .white; Sample.ramadan(m, 9) { $0[.dhuhr].addingTimeInterval(-1500) } }),
            ("ramadan-prayer", open(.prayer) { m in Sample.ramadan(m, 9) { $0[.asr].addingTimeInterval(1500) } }),
            ("ramadan-ten", open(.home) { m in Sample.ramadan(m, 23) { $0[.asr].addingTimeInterval(1500) }; m.read(.daily) }),
            ("ramadan-read", open(.home) { m in Sample.ramadan(m, 9) { $0[.maghrib].addingTimeInterval(600) }; m.read(.iftar) }),
            ("live-iftar", Sample.model { m in Sample.ramadan(m, 9) { $0[.maghrib].addingTimeInterval(-1450) } }),
            ("live-suhoor", Sample.model { m in Sample.ramadan(m, 9) { $0[.fajr].addingTimeInterval(-1450) } }),
            ("alert-iftar", Sample.model { m in Sample.ramadan(m, 9) { $0[.maghrib] } }),
            ("alert-suhoor", Sample.model { m in Sample.ramadan(m, 9, alerts: true) { $0[.fajr].addingTimeInterval(-2690) } }),
            ("prayer", open(.prayer) { _ in }),
            ("prayer-night", open(.prayer) { m in m.tick(m.schedule.today[.isha].addingTimeInterval(1800)) }),
            ("music-empty", open(.media) { _ in }),
            ("calendar", open(.calendar) { m in
                let e: (String, Int, Int, UInt32, String?) -> CalendarService.Event = { t, h, len, c, l in
                    let s = Calendar.current.date(bySettingHour: h, minute: 0, second: 0, of: Sample.noon)!
                    return .init(id: t, title: t, start: s, end: s.addingTimeInterval(Double(len) * 3600), color: Color(hex: c), link: l.flatMap(URL.init))
                }
                m.calendar.setPreview([m.today: [e("ميعاد الدكتور", 11, 1, 0x5FD08A, nil), e("اجتماع مع العميل", 15, 1, 0x3E8BFF, "https://meet.google.com/x")],
                                       DayKey.of(Sample.noon + 3 * 86400): [e("سفر", 9, 3, 0xF2A33A, nil)]])
            }),
            ("calendar-ask", open(.calendar) { _ in }),
            ("camera", open(.camera) { $0.camera.setPreview(.denied) }),
            ("game-snake", open(.games) { $0.games.setPreview(snakeSteps: 13) }),
            ("game-tiles", open(.games) { $0.games.kind = .tiles; $0.games.setPreview(tiles: Game2048(cells: [2, 4, 8, 16, 256, 128, 64, 32, 512, 1024, 2048, 4, 0, 0, 2, 2])) }),
            ("game-memory", open(.games) { m in
                m.games.kind = .memory
                let cards = m.games.memory.cards
                for face in 0..<4 { for i in cards.indices where cards[i].face == face { m.games.flip(i) } }
                m.games.flip(cards.firstIndex { $0.face == 7 }!)
            }),
            ("game-xo", open(.games) { $0.games.kind = .xo; $0.games.playXO(4) }),
            ("music", open(.media) { $0.music.setPreview(Sample.track, lyrics: Sample.lyrics) }),
            ("radio", open(.media) { $0.media = .radio; $0.radio.setPreview(.playing, station: Station.all[0]) }),
            ("focus", open(.focus) { $0.pomodoro.toggle(at: Sample.noon - 400) }),
            ("focus-timer", open(.focus) { $0.focusMode = .timer }),
            ("files", open(.files) { $0.setPreview(alert: nil, files: ["/System/Applications/Music.app", "/etc/hosts", "/Applications"].map { URL(fileURLWithPath: $0) }) }),
            ("clipboard", open(.clipboard) { $0.clipboard.setPreview(["أهلًا بيك! الأوردر هيوصلك بكرة إن شاء الله", "#FF375F", "12 شارع التحرير، الدقي", "https://example.com/product?id=5", "نص خامس"]) }),
            ("monitor", open(.monitor) { $0.monitor.setPreview() }),
            ("tools", open(.tools) { $0.tasbeehCount = 23 }),
        ]
        states.append(("youtube", open(.media) { $0.media = .youtube
            $0.youtube.setPreview((0..<8).map { (topic: "قرآن", video: YouTubeVideo(id: "sample\($0)", title: "عنوان فيديو للتجربة رقم \($0) وطويل شوية", channel: "اسم القناة", published: Date())) }) }))
        for (name, m) in states {
            write(IslandRoot(model: m).background(LinearGradient(colors: [Color(hex: 0xC9D6DF), Color(hex: 0x7F9BB0)], startPoint: .top, endPoint: .bottom)),
                  NSSize(width: 1470, height: name == "youtube" ? 620 : name.hasPrefix("live") || name.hasPrefix("alert") || name.hasPrefix("horizon") ? 60 : name == "camera" ? 440 : 360), folder, name, .darkAqua)
        }
        for p in SettingsPage.allCases {
            let m = Sample.model()
            if p == .connections { Sample.reminders(m); m.prefs.mcp = true }
            write(SettingsDetail(model: m, page: p).environment(\.layoutDirection, .rightToLeft).environment(\.locale, Locale(identifier: "ar_EG@numbers=latn")).background(Color(nsColor: .windowBackgroundColor)),
                  NSSize(width: 610, height: p == .youtube || p == .companion ? 560 : p == .worship ? 700 : 900), folder, "settings-\(p)", .darkAqua)
        }
    }

    private static func write(_ root: some View, _ size: NSSize, _ folder: URL, _ name: String, _ look: NSAppearance.Name) {
        let view = NSHostingView(rootView: root)
        view.frame = NSRect(origin: .zero, size: size)
        let window = ActiveWindow(contentRect: view.frame, styleMask: .borderless, backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.appearance = NSAppearance(named: look)
        window.contentView = view
        view.layoutSubtreeIfNeeded()
        RunLoop.main.run(until: Date().addingTimeInterval(name == "youtube" ? 2 : name == "prayer" || name.hasSuffix("call") ? 2 : 0.35))
        guard let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return }
        view.cacheDisplay(in: view.bounds, to: rep)
        try? rep.representation(using: .png, properties: [:])?.write(to: folder.appendingPathComponent("\(name).png"))
    }
}
