import AppKit
import GeziraCore
import Observation
import ServiceManagement
import SwiftUI

enum Tab: CaseIterable {
    case home, prayer, calendar, media, focus, files, clipboard, camera, games, monitor, tools

    var title: String {
        switch self {
        case .home: "يومي"; case .prayer: "الصلاة"; case .calendar: "الكالندر"; case .camera: "كاميرا"; case .games: "ألعاب"; case .media: "ميوزك"; case .focus: "تركيز"
        case .files: "ملفات"; case .clipboard: "اللي نسخته"; case .monitor: "الجهاز"; case .tools: "أدوات"
        }
    }
    /// The word beside the notch that leads here.
    var word: Tab { switch self { case .clipboard: .files; case .monitor: .tools; default: self } }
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
    var tab: Tab = .home { didSet { if tab != oldValue { visibilityChanged() } } }
    var media: MediaPage = .music { didSet { if media != oldValue { visibilityChanged() } } }
    var focusMode: FocusMode = .pomodoro
    /// The week's charts instead of today, on the first page.
    var showsWeek = false
    /// The verse and hadith of the day or a set of adhkar, instead of today.
    var reading: ReadingPage?
    /// Where the user is dragging the sun, 0...1 along the line.
    var scrub: Double?
    /// The time picked on the line for a new task.
    var draft: TaskDraft?
    /// Goes up when the task field should take the keyboard.
    var wantsTaskField = 0
    private(set) var alert: IslandAlert?

    // Time
    private(set) var now: Date
    private(set) var schedule: PrayerSchedule
    private(set) var horizon: Horizon
    private(set) var isCalling = false
    /// `now` to the minute, which is enough for the sky.
    private(set) var sunTime: Date
    var today: String { DayKey.of(now) }
    var sky: Color { schedule.period(at: now).sky }
    /// What Ramadan is waiting for now; nil in the rest of the year.
    var fast: Fast? { prefs.ramadan ? Fast(now: now, schedule: schedule) : nil }
    /// Today is a day of Ramadan, and which.
    var ramadanDay: Int? { prefs.ramadan && schedule.today.hijri.isRamadan ? schedule.today.hijri.day : nil }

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
    let reminders = RemindersService()
    let camera = CameraService()
    let games = GameCenter()
    private(set) var isMicMuted = false

    @ObservationIgnored let airDropWatcher = AirDropWatcher()
    @ObservationIgnored var requestClose: () -> Void = {}
    @ObservationIgnored let hotKey = HotKey()
    /// The system refused the shortcut.
    private(set) var shortcutFailed = false
    @ObservationIgnored private lazy var bridge = BridgeServer { [weak self] in
        guard let self else { throw MCP.Failure("Gezira is closing.") }
        return try self.answer($0, from: $1)
    }
    @ObservationIgnored var openSettings: (SettingsPage) -> Void = { _ in }
    @ObservationIgnored private let recordsFile: JSONFile<Records>
    @ObservationIgnored private let prefsFile: JSONFile<Preferences>
    @ObservationIgnored private let persists: Bool
    @ObservationIgnored private let defaults = UserDefaults.standard
    @ObservationIgnored private var heartbeat: Timer?
    @ObservationIgnored private var alertTask: Task<Void, Never>?
    @ObservationIgnored private var saveTask: Task<Void, Never>?
    @ObservationIgnored private var announcedTasks: Set<UUID> = []
    @ObservationIgnored private var announcedSuhoor: Date?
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
        var p = persists ? prefsFile.load(defaults: initial) : initial
        if !p.hasMetTheSky { p.look = .sky; p.hasMetTheSky = true }
        prefs = p
        records = persists ? recordsFile.load(defaults: Records()) : Records()
        self.now = now
        let s = PrayerSchedule(now: now, city: City.find(p.cityID), hijriShift: p.hijriShift)
        schedule = s
        horizon = Horizon(now: now, schedule: s)
        sunTime = now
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
        applyShortcut()
        loadReminders()
        bridge.setRunning(prefs.mcp)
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
        if !cal.isDate(previous, inSameDayAs: date) { schedule = PrayerSchedule(now: date, city: city, hijriShift: prefs.hijriShift); loadReminders() }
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
            let isIftar = p.prayer == .maghrib && ramadanDay != nil
            show(.init(symbol: p.prayer.symbol, title: "حان وقت \(isIftar ? "الفطار" : p.name)", detail: clock(p.date)), for: 20)
        }
        // Also when the Mac wakes up inside these minutes.
        if prefs.prayerAlerts, let f = fast, f.phase == .suhoor, f.remaining(at: date) <= 45 * 60, announcedSuhoor != f.end {
            announcedSuhoor = f.end
            show(.init(symbol: Fast.Phase.suhoor.symbol, title: "وقت السحور", detail: "فاضل " + f.remainingText(at: date)), for: 20)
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
        let minute = Date(timeIntervalSince1970: (now.timeIntervalSince1970 / 60).rounded(.down) * 60)
        if minute != sunTime { sunTime = minute }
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

    func opened() {
        // Hovering the notch must never switch the camera on by itself.
        if tab == .camera { tab = .home }
        pruneFiles()
        loadReminders()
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
        if reading == .daily { reading = nil }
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
        if let f = lastHourOfFast { return (Countdown.format(f.remaining(at: now)), true) }
        return nil
    }

    var hadithOfTheDay: Hadith { Readings.all.hadith(on: now, ramadanDay: ramadanDay) }
    /// The half hour from Maghrib in Ramadan.
    var isIftarTime: Bool { ramadanDay != nil && (0..<1800).contains(now.timeIntervalSince(schedule.today[.maghrib])) }

    /// The hour before iftar and before the end of suhoor shows beside the notch, unless something else is counting there.
    var lastHourOfFast: Fast? {
        guard !pomodoro.countdown.isActive, !countdown.isActive, !stopwatch.isRunning, let f = fast, f.remaining(at: now) < 3600 else { return nil }
        return f
    }

    // MARK: Tasks and tasbeeh

    /// The new task's id, when it is kept here and not in the Reminders app.
    @discardableResult
    func addTask(_ title: String, start: Int?, end: Int?, day: String? = nil) -> UUID? {
        let t = title.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return nil }
        if prefs.showsReminders, !prefs.newTaskList.isEmpty, reminders.add(t, day: day ?? today, start: start, to: prefs.newTaskList) { return nil }
        let new = TaskItem(title: t, day: day ?? today, start: start, end: end)
        records.tasks.append(new)
        return new.id
    }

    /// The day's own tasks and its reminders, with the late ones when the day is today.
    func allTasks(for day: String) -> [TaskItem] {
        var r = Records()
        r.tasks = records.tasks + reminders.tasks
        return day == today ? r.tasks(for: day) : r.tasks.filter { $0.day == day }.sorted { ($0.start ?? 9999) < ($1.start ?? 9999) }
    }

    func loadReminders() { if persists { reminders.load(isOn: prefs.showsReminders, hidden: prefs.hiddenReminderLists) } }
    func stopBridge() { bridge.setRunning(false) }
    func applyShortcut() { if persists { shortcutFailed = !hotKey.set(prefs.shortcut) } }

    func toggleTask(_ t: TaskItem) {
        if reminders.contains(t) { reminders.toggle(t); return }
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

    // MARK: Adhkar of the day

    func dhikrKey(_ set: DhikrSet) -> String { set.key(at: now, schedule.today) }
    func isSaid(_ set: DhikrSet) -> Bool { records.nextDhikr(dhikrKey(set), Readings.all[set], today) == nil || set != .prayer && records.isDone(set.rawValue, today) }
    var dueAdhkar: DhikrSet? { DhikrSet.due(at: now, schedule.today, isDone: isSaid) }

    /// Finishing the morning's or evening's also ticks it on the prayer page.
    func say(_ set: DhikrSet, _ index: Int) {
        let key = dhikrKey(set), all = Readings.all[set]
        records.sayDhikr(key, index, all, today)
        let finished = records.dhikrCount(key, index, today) >= all[index].times
        NSHapticFeedbackManager.defaultPerformer.perform(finished ? .levelChange : .generic, performanceTime: .now)
        if set != .prayer, records.nextDhikr(key, all, today) == nil, records.extras.contains(where: { $0.id == set.rawValue }), !records.isDone(set.rawValue, today) {
            records.toggleWorship(set.rawValue, today)
        }
    }

    func read(_ page: ReadingPage) { showsWeek = false; reading = page; tab = .home }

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
        if prefs.cityID != old.cityID || prefs.hijriShift != old.hijriShift { schedule = PrayerSchedule(now: now, city: city, hijriShift: prefs.hijriShift); moveSun() }
        if prefs.companion.isEnabled != old.companion.isEnabled || prefs.companion.minutes != old.companion.minutes { scheduleCompanion() }
        if prefs.focus.work != old.focus.work, !pomodoro.countdown.isActive { pomodoro.setWork(minutes: prefs.focus.work) }
        guard persists else { return }
        if prefs.shortcut != old.shortcut { applyShortcut() }
        if prefs.showsReminders != old.showsReminders || prefs.hiddenReminderLists != old.hiddenReminderLists { loadReminders() }
        if prefs.mcp != old.mcp { bridge.setRunning(prefs.mcp) }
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
    enum Presentation: Equatable { case idle, live, alert, open }

    var presentation: Presentation {
        if isOpen { return .open }
        if alert != nil { return .alert }
        return liveTime != nil || music.isPlaying || radio.isOn || headphones.isFresh ? .live : .idle
    }

    var openSize: CGSize {
        // One width, so the words beside the notch never move.
        let w = min(screen.width - 80, 1040)
        switch tab {
        case .camera: return CGSize(width: w, height: notch.height + 372)
        case .media where media == .youtube:
            return CGSize(width: min(max(w, prefs.youtubeWidth), screen.width - 80), height: min(max(400, prefs.youtubeHeight), screen.height - 150))
        default: return CGSize(width: w, height: notch.height + 292)
        }
    }

    /// Changes when the user goes to another page, not when time passes.
    var page: String { "\(tab) \(media) \(focusMode) \(showsWeek) \(reading == nil) \(horizon.isNight) \(radio.isOn) \(music.track == nil)" }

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
        let font = NSFont.ui(ofSize: 13)
        func width(_ s: String) -> CGFloat { (s as NSString).size(withAttributes: [.font: font]).width }
        return min(max(width(alert.title) + 52, width(alert.detail) + 30, 110), 330)
    }
}
