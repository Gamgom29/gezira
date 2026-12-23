import AppKit
import GeziraCore
import Observation
import ServiceManagement
import SwiftUI

enum Tab: CaseIterable {
    case home, prayer, calendar, media, focus, files, clipboard, camera, games, monitor, tools

    var title: String {
        switch self {
        case .home: "الرئيسية"; case .prayer: "الصلاة والعبادات"; case .calendar: "الكالندر"; case .camera: "الكاميرا"; case .games: "الألعاب"; case .media: "الصوت والفيديو"; case .focus: "التركيز"
        case .files: "الملفات"; case .clipboard: "اللي نسخته"; case .monitor: "الجهاز"; case .tools: "الاختصارات"
        }
    }
    var symbol: String {
        switch self {
        case .home: "house.fill"; case .prayer: "sun.horizon.fill"; case .calendar: "calendar"; case .camera: "camera.fill"; case .games: "gamecontroller.fill"; case .media: "music.note"; case .focus: "timer"
        case .files: "tray.fill"; case .clipboard: "doc.on.clipboard.fill"; case .monitor: "gauge.with.dots.needle.50percent"; case .tools: "square.grid.2x2.fill"
        }
    }
}

enum MediaPage: CaseIterable {
    case music, radio, youtube
    var title: String { switch self { case .music: "ميوزك"; case .radio: "إذاعة القرآن الكريم"; case .youtube: "يوتيوب" } }
    var symbol: String { switch self { case .music: "music.note"; case .radio: "dot.radiowaves.left.and.right"; case .youtube: "play.rectangle.fill" } }
}

enum FocusMode: CaseIterable {
    case pomodoro, timer, stopwatch
    var title: String { switch self { case .pomodoro: "بومودورو"; case .timer: "تايمر"; case .stopwatch: "ساعة إيقاف" } }
}

struct IslandAlert: Equatable {
    let id = UUID()
    var symbol: String
    var title: String
    var detail = ""
    var detailSymbol: String?
    /// nil follows the sky.
    var color: Color?
    var motion: Companion.Motion?
    var sound = true
}

@MainActor @Observable
final class AppModel {
    // Island
    var notch = CGSize(width: 185, height: 32)
    var screen = CGSize(width: 1470, height: 956)
    var isOpen = false
    var isPinned = false
    var isDropTargeted = false
    var tab: Tab = .home { willSet { keepReach() } didSet { if tab != oldValue { visibilityChanged() } } }
    var media: MediaPage = .music { willSet { keepReach() } didSet { if media != oldValue { visibilityChanged() } } }
    var focusMode: FocusMode = .pomodoro
    private(set) var alert: IslandAlert?

    // Time
    private(set) var now: Date
    private(set) var schedule: PrayerSchedule
    private(set) var horizon: Horizon
    private(set) var isCalling = false
    var today: String { DayKey.of(now) }
    var sky: Color { schedule.period(at: now).sky }

    // Focus
    var pomodoro: Pomodoro
    var countdown = Countdown(duration: 10 * 60)
    var stopwatch = Stopwatch()

    // Saved data
    var records: Records { didSet { if records != oldValue { saveSoon() } } }
    var prefs: Preferences { didSet { if prefs != oldValue { prefsChanged(from: oldValue) } } }
    private(set) var files: [URL] = []
    private(set) var launchesAtLogin = false
    var tasbeehIndex = 0
    var tasbeehCount = 0

    // Services
    let music = MusicService()
    let radio = RadioService()
    let youtube = YouTubeService()
    let battery = BatteryService()
    let headphones = HeadphoneService()
    let clipboard = ClipboardService()
    let monitor = MonitorService()
    let keepAwake = KeepAwake()
    let calendar = CalendarService()
    let camera = CameraService()
    let games = GameCenter()
    private(set) var isMicMuted = false

    @ObservationIgnored let airDropWatcher = AirDropWatcher()
    @ObservationIgnored var requestClose: () -> Void = {}
    @ObservationIgnored var openSettings: (SettingsPage) -> Void = { _ in }
    @ObservationIgnored private let recordsFile: JSONFile<Records>
    @ObservationIgnored private let prefsFile: JSONFile<Preferences>
    @ObservationIgnored private let persists: Bool
    @ObservationIgnored private let defaults = UserDefaults.standard
    @ObservationIgnored private var heartbeat: Timer?
    @ObservationIgnored private var alertTask: Task<Void, Never>?
    @ObservationIgnored private var saveTask: Task<Void, Never>?
    @ObservationIgnored private var announcedTasks: Set<UUID> = []
    @ObservationIgnored private var announcedEvents: Set<String> = []
    @ObservationIgnored private var nextCompanion = Date.distantFuture
    @ObservationIgnored private var phrase = Int.random(in: 0..<Companion.phrases.count)

    /// `storage` nil keeps everything in memory, for previews and tests.
    init(now: Date = Date(), storage: URL? = JSONFile<Records>.folder) {
        persists = storage != nil
        recordsFile = JSONFile("records.json", in: storage ?? URL(fileURLWithPath: "/dev/null"))
        prefsFile = JSONFile("preferences.json", in: storage ?? URL(fileURLWithPath: "/dev/null"))
        var initial = Preferences()
        if persists {
            // Settings saved by version 0.1.
            initial.cityID = UserDefaults.standard.string(forKey: "city") ?? initial.cityID
            initial.prayerAlerts = UserDefaults.standard.object(forKey: "prayerAlerts") as? Bool ?? true
        }
        let p = persists ? prefsFile.load(defaults: initial) : initial
        prefs = p
        records = persists ? recordsFile.load(defaults: Records()) : Records()
        self.now = now
        let s = PrayerSchedule(now: now, city: City.find(p.cityID))
        schedule = s
        horizon = Horizon(now: now, schedule: s)
        isCalling = s.isCalling(at: now)
        pomodoro = Pomodoro(config: p.focus)
        radio.volume = p.radioVolume
        camera.isDisabled = !persists
        camera.onPhoto = { [weak self] in self?.add([$0]) }
        games.onScore = { [weak self] game, score in
            guard let self else { return }
            let old = self.records.gameBest[game.rawValue]
            // Fewer tries are better in the memory game.
            if old == nil || (game == .memory ? score < old! : score > old!) { self.records.gameBest[game.rawValue] = score }
        }
        radio.select(Station.all.first { $0.id == p.station } ?? Station.all[0], play: false)
        if persists { files = (defaults.stringArray(forKey: "files") ?? []).map { URL(fileURLWithPath: $0) } }
    }

    func start() {
        launchesAtLogin = SMAppService.mainApp.status == .enabled
        // Only one thing plays at a time.
        radio.willPlay = { [weak self] in if self?.music.isPlaying == true { self?.music.playPause() } }
        music.onPlaying = { [weak self] in if self?.radio.isOn == true { self?.radio.stop() } }
        music.start()

        battery.onPlug = { [weak self] p in
            guard let self, self.prefs.batteryAlerts else { return }
            self.show(.init(symbol: "bolt.fill", title: "بيشحن", detail: "\(p)%", color: .good, sound: false), for: 4)
        }
        battery.onLow = { [weak self] p in
            guard let self, self.prefs.batteryAlerts else { return }
            self.show(.init(symbol: "battery.25percent", title: "بطارية ضعيفة", detail: "\(p)%", color: .bad))
        }
        battery.start()
        headphones.isEnabled = { [weak self] in self?.prefs.headphoneAlerts ?? false }
        headphones.start()

        clipboard.cleans = { [weak self] in self?.prefs.cleansLinks ?? false }
        clipboard.onCleaned = { [weak self] in
            self?.show(.init(symbol: "link", title: "الرابط اتنضف", detailSymbol: "sparkles", color: .good, sound: false), for: 3)
        }
        clipboard.setRunning(prefs.keepsClipboard)
        airDropWatcher.onArrival = { [weak self] url in
            self?.add([url])
            self?.show(.init(symbol: "dot.radiowaves.left.and.right", title: "وصلك AirDrop", detailSymbol: "checkmark.circle.fill", color: Color(hex: 0x3E8BFF)))
        }
        airDropWatcher.setRunning(prefs.airDropAlerts)
        isMicMuted = Audio.isMicMuted
        scheduleCompanion()

        let timer = Timer(timeInterval: 1, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.tick(Date()) } }
        timer.tolerance = 0.1
        RunLoop.main.add(timer, forMode: .common)
        heartbeat = timer
    }

    // MARK: Clock tick

    func tick(_ date: Date) {
        let previous = now
        now = date
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = city.timeZone
        if !cal.isDate(previous, inSameDayAs: date) { schedule = PrayerSchedule(now: date, city: city) }
        moveSun()

        if countdown.finishIfDue(at: date) {
            show(.init(symbol: "timer", title: "الوقت خلص", detail: Countdown.format(countdown.duration)))
        }
        switch pomodoro.tick(prefs.focus, at: date) {
        case .workFinished(let m):
            logFocus(m)
            show(.init(symbol: "cup.and.saucer.fill", title: "خد استراحة", detail: Countdown.format(pomodoro.countdown.duration)))
        case .breakFinished:
            show(.init(symbol: "timer", title: "يلا نركّز", detail: Countdown.format(pomodoro.countdown.duration)))
        case .allFinished(let m):
            logFocus(m)
            show(.init(symbol: "checkmark.seal.fill", title: "خلّصت كل الجلسات", detail: "\(records.focusLog[today]?.minutes ?? 0) د", color: .good))
        case nil: break
        }

        if prefs.taskAlerts {
            let minute = minuteOfDay
            for t in records.tasks where !t.isDone && t.day == today && t.start == minute && announcedTasks.insert(t.id).inserted {
                show(.init(symbol: "checklist", title: "دلوقتي: \(t.title)", detail: Self.timeRange(t) ?? "", color: .task))
            }
        }
        if prefs.eventAlerts {
            calendar.refreshUpcoming(at: date)
            if let e = calendar.upcoming.first(where: { (0...600).contains($0.start.timeIntervalSince(date)) && !announcedEvents.contains($0.id) }) {
                announcedEvents.insert(e.id)
                let minutes = Int((e.start.timeIntervalSince(date) / 60).rounded(.up))
                show(.init(symbol: "calendar", title: e.title, detail: minutes < 1 ? "دلوقتي" : "بعد " + ArabicText.duration(minutes: minutes), color: Color(hex: 0x3E8BFF)), for: 12)
            }
        }
        if prefs.prayerAlerts, let p = schedule.justStarted(from: previous, to: date) {
            show(.init(symbol: p.prayer.symbol, title: "حان وقت \(p.name)", detail: clock(p.date)), for: 20)
        }
        if date >= nextCompanion {
            if alert == nil, !isOpen { showCompanion() }
            scheduleCompanion()
        }
    }

    /// The self test shows another time of day.
    func setPreview(sunAt date: Date) {
        holdsSun = false
        let real = now
        now = date; moveSun(); now = real
        holdsSun = true
    }
    @ObservationIgnored private var holdsSun = false

    /// Set only when something changed, so that the closed island is not redrawn every second.
    private func moveSun() {
        guard !holdsSun else { return }
        let h = Horizon(now: now, schedule: schedule), calling = schedule.isCalling(at: now)
        if h != horizon { horizon = h }
        if calling != isCalling { isCalling = calling }
    }

    var minuteOfDay: Int {
        let c = DayKey.calendar.dateComponents([.hour, .minute], from: now)
        return c.hour! * 60 + c.minute!
    }

    private func logFocus(_ minutes: Int) {
        records.focusLog[today, default: FocusDay()].minutes += minutes
        records.focusLog[today]!.sessions += 1
    }

    // MARK: Companion

    private func scheduleCompanion() {
        nextCompanion = prefs.companion.isEnabled ? now.addingTimeInterval(Double(max(1, prefs.companion.minutes) * 60)) : .distantFuture
    }

    func showCompanion() {
        let c = prefs.companion, hour = minuteOfDay / 60
        var text = Companion.phrases[phrase % Companion.phrases.count]
        phrase += 1
        if persists, (5..<11).contains(hour), defaults.string(forKey: "greeted") != today {
            text = "صباح الخير"
            defaults.set(today, forKey: "greeted")
        }
        show(.init(symbol: c.symbol, title: text, color: Color(hex: c.color), motion: c.motion, sound: false), for: 6)
    }

    // MARK: Alerts

    func show(_ new: IslandAlert, for seconds: Double = 8) {
        alert = new
        if new.sound { NSSound(named: "Glass")?.play() }
        alertTask?.cancel()
        alertTask = Task { [weak self] in
            try? await Task.sleep(for: .seconds(seconds))
            if !Task.isCancelled { self?.alert = nil }
        }
    }

    func setPreview(alert: IslandAlert?, files: [URL]) { self.alert = alert; self.files = files }

    // MARK: Visibility

    /// How far down the island reached before a tab change moved the tab bar away from the pointer.
    @ObservationIgnored var reach: CGFloat = 0
    private func keepReach() { if isOpen { reach = max(reach, openSize.height + Self.tabGap + Self.tabBar.height) } }

    func opened() {
        // Hovering the notch must never switch the camera on by itself.
        if tab == .camera { tab = .home }
        pruneFiles()
        music.refresh()
        isMicMuted = Audio.isMicMuted
        youtube.resumeOnOpen()
        isOpen = true
        visibilityChanged()
    }

    func closed() {
        isOpen = false
        isPinned = false
        isDropTargeted = false
        youtube.pauseForClose()
        visibilityChanged()
    }

    private func visibilityChanged() {
        monitor.setRunning(isOpen && tab == .monitor)
        camera.setRunning(isOpen && tab == .camera)
        if !isOpen || tab != .games { games.pause() }
        if isOpen, tab == .media, media == .youtube { youtube.loadHome(prefs.channels) }
    }

    func watch(_ url: URL) { youtube.open(url); isPinned = true }

    // MARK: Focus

    func togglePomodoro() { tick(Date()); pomodoro.toggle(at: now) }
    func toggleTimer() { tick(Date()); countdown.toggle(at: now) }
    func toggleStopwatch() { tick(Date()); stopwatch.toggle(at: now) }

    /// What the closed island counts, and whether it is moving.
    var liveTime: (text: String, running: Bool)? {
        if pomodoro.countdown.isActive { return (Countdown.format(pomodoro.countdown.remaining(at: now)), pomodoro.countdown.isRunning) }
        if countdown.isActive { return (Countdown.format(countdown.remaining(at: now)), countdown.isRunning) }
        if stopwatch.isRunning { return (Countdown.format(stopwatch.elapsed(at: now).rounded(.down)), true) }
        return nil
    }

    // MARK: Tasks and tasbeeh

    func addTask(_ title: String, start: Int?, end: Int?, day: String? = nil) {
        let t = title.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return }
        records.tasks.append(TaskItem(title: t, day: day ?? today, start: start, end: end))
    }

    func toggleTask(_ t: TaskItem) {
        guard let i = records.tasks.firstIndex(where: { $0.id == t.id }) else { return }
        records.tasks[i].isDone.toggle()
        // A task carried over counts on the day it gets done.
        if records.tasks[i].isDone { records.tasks[i].day = today }
    }

    func removeTask(_ t: TaskItem) { records.tasks.removeAll { $0.id == t.id } }

    var adhkar: [Dhikr] { records.adhkar.filter(\.isEnabled) }
    var dhikr: Dhikr? { adhkar.isEmpty ? nil : adhkar[tasbeehIndex % adhkar.count] }

    func tasbeeh() {
        guard let d = dhikr else { return }
        tasbeehCount += 1
        records.tasbeehLog[today, default: 0] += 1
        NSHapticFeedbackManager.defaultPerformer.perform(tasbeehCount >= d.count ? .levelChange : .generic, performanceTime: .now)
        if tasbeehCount >= d.count { nextDhikr() }
    }

    func nextDhikr() { tasbeehCount = 0; tasbeehIndex = adhkar.isEmpty ? 0 : (tasbeehIndex + 1) % adhkar.count }
    func restartTasbeeh() { tasbeehCount = 0; tasbeehIndex = 0 }

    // MARK: Files

    func add(_ urls: [URL]) {
        for url in urls where url.isFileURL && !files.contains(url) { files.append(url) }
        saveFiles()
    }
    func remove(_ url: URL) { files.removeAll { $0 == url }; saveFiles() }
    func clearFiles() { files = []; saveFiles() }

    /// Drops entries whose file was moved or deleted since they were added.
    func pruneFiles() {
        let existing = files.filter { FileManager.default.fileExists(atPath: $0.path) }
        if existing.count != files.count { files = existing; saveFiles() }
    }
    private func saveFiles() { if persists { defaults.set(files.map(\.path), forKey: "files") } }

    func airDrop(_ urls: [URL]) {
        guard !urls.isEmpty, let service = NSSharingService(named: .sendViaAirDrop) else { return }
        NSApp.activate(ignoringOtherApps: true)
        service.perform(withItems: urls)
    }

    // MARK: Settings

    var city: City { City.find(prefs.cityID) }

    private func prefsChanged(from old: Preferences) {
        saveSoon()
        if prefs.cityID != old.cityID { schedule = PrayerSchedule(now: now, city: city); moveSun() }
        if prefs.companion.isEnabled != old.companion.isEnabled || prefs.companion.minutes != old.companion.minutes { scheduleCompanion() }
        if prefs.focus.work != old.focus.work, !pomodoro.countdown.isActive { pomodoro.setWork(minutes: prefs.focus.work) }
        guard persists else { return }
        if prefs.keepsClipboard != old.keepsClipboard { clipboard.setRunning(prefs.keepsClipboard) }
        if prefs.airDropAlerts != old.airDropAlerts { airDropWatcher.setRunning(prefs.airDropAlerts) }
    }

    private func saveSoon() {
        guard persists else { return }
        saveTask?.cancel()
        saveTask = Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(400))
            if !Task.isCancelled { self?.saveNow() }
        }
    }

    func saveNow() {
        guard persists else { return }
        recordsFile.save(records)
        prefsFile.save(prefs)
    }

    func setLaunchesAtLogin(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch { NSLog("Gezira: login item change failed: \(error)") }
        launchesAtLogin = SMAppService.mainApp.status == .enabled
    }

    func toggleMic() {
        if let muted = Audio.toggleMicMute() { isMicMuted = muted }
        else { show(.init(symbol: "mic.slash.fill", title: "المايك ده مش بيتقفل", sound: false), for: 3) }
    }

    // MARK: Text

    func clock(_ date: Date, suffix: Bool = true) -> String {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = city.timeZone
        let c = cal.dateComponents([.hour, .minute], from: date)
        return Self.clock(minutes: c.hour! * 60 + c.minute!, suffix: suffix)
    }

    static func clock(minutes m: Int, suffix: Bool = true) -> String {
        let h = m / 60 % 24, h12 = h % 12 == 0 ? 12 : h % 12
        return String(format: "%d:%02d", h12, m % 60) + (suffix ? (h < 12 ? " ص" : " م") : "")
    }

    static func timeRange(_ t: TaskItem) -> String? {
        guard let s = t.start, let e = t.end else { return nil }
        // Isolated left-to-right, so the start stays before the end.
        return "\u{2066}\(clock(minutes: s, suffix: false))–\(clock(minutes: e, suffix: false))\u{2069}" + (e % 1440 / 60 < 12 ? " ص" : " م")
    }

    var next: PrayerMoment { schedule.next(after: now) }
    var timeToNext: String { "بعد " + ArabicText.duration(minutes: Int((next.date.timeIntervalSince(now) / 60).rounded(.up))) }

    // MARK: Geometry

    nonisolated static let flare: CGFloat = 12
    static let tabBar = CGSize(width: 506, height: 40)
    static let tabGap: CGFloat = 8

    enum Presentation: Equatable { case idle, live, alert, open }

    var presentation: Presentation {
        if isOpen { return .open }
        if alert != nil { return .alert }
        return liveTime != nil || music.isPlaying || radio.isOn || headphones.isFresh ? .live : .idle
    }

    var openSize: CGSize {
        let w = min(screen.width - 80, 1390)
        func size(_ width: CGFloat, _ height: CGFloat) -> CGSize { CGSize(width: min(width, w), height: notch.height + height) }
        switch tab {
        case .home:
            let shown = HomeWidget.allCases.filter { !prefs.hiddenWidgets.contains($0) }
            let share = shown.reduce(0) { $0 + $1.weight } / HomeWidget.allCases.reduce(0) { $0 + $1.weight }
            return CGSize(width: max(560, w * share), height: notch.height + 186)
        // Most tabs share one height, so the tab bar stays under the pointer.
        case .prayer: return size(1060, 186)
        case .calendar: return size(1000, 196)
        case .camera: return size(660, 326)
        case .games: return size(900, 270)
        case .media:
            switch media {
            case .music: return size(940, 238)
            case .radio: return size(940, 238)
            case .youtube:
                return CGSize(width: min(max(560, prefs.youtubeWidth), w), height: min(max(340, prefs.youtubeHeight), screen.height - 150))
            }
        case .focus: return size(980, 186)
        case .files: return size(860, 186)
        case .clipboard: return size(940, 186)
        case .monitor: return size(1060, 186)
        case .tools: return size(1180, 186)
        }
    }

    /// Size of the island itself, without the flares that blend it into the screen edge.
    var islandSize: CGSize {
        switch presentation {
        case .idle: notch
        case .live: CGSize(width: notch.width + (liveTime.map { $0.text.count > 5 ? 148 : 124 } ?? 84), height: notch.height)
        case .alert: CGSize(width: notch.width + 2 * alertSide, height: notch.height)
        case .open: openSize
        }
    }

    /// Both sides of the notch are as wide as the longer text needs, so the title is never hidden behind the camera.
    private var alertSide: CGFloat {
        guard let alert else { return 0 }
        let font = NSFont.systemFont(ofSize: 13, weight: .semibold)
        func width(_ s: String) -> CGFloat { (s as NSString).size(withAttributes: [.font: font]).width }
        return min(max(width(alert.title) + 52, width(alert.detail) + 30, 110), 330)
    }
}
