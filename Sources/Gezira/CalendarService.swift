import AppKit
import EventKit
import GeziraCore
import Observation
import SwiftUI

/// Reads the calendars of the Mac's own Calendar app. Nothing leaves the Mac.
@MainActor @Observable
final class CalendarService {
    struct Event: Identifiable, Equatable {
        var id: String
        var title: String
        var start: Date
        var end: Date
        var isAllDay = false
        var color: Color
        /// The video call, when there is one.
        var link: URL?
    }

    private(set) var events: [String: [Event]] = [:]
    private(set) var hasAccess = EKEventStore.authorizationStatus(for: .event) == .fullAccess
    var isDenied: Bool { [.denied, .restricted, .writeOnly].contains(EKEventStore.authorizationStatus(for: .event)) }

    @ObservationIgnored private lazy var store = EKEventStore()
    @ObservationIgnored private var observer: Any?
    @ObservationIgnored private var isPreview = false
    @ObservationIgnored private var month = Date()
    @ObservationIgnored private(set) var upcoming: [Event] = []
    @ObservationIgnored private var upcomingRead = Date.distantPast

    func requestAccess() {
        Task {
            NSApp.activate(ignoringOtherApps: true)
            hasAccess = (try? await store.requestFullAccessToEvents()) ?? false
            load(month: month)
        }
    }

    func load(month date: Date) {
        month = date
        guard !isPreview else { return }
        hasAccess = EKEventStore.authorizationStatus(for: .event) == .fullAccess
        guard hasAccess, let range = DayKey.calendar.dateInterval(of: .month, for: date) else { return }
        watch()
        var byDay: [String: [Event]] = [:]
        for e in read(range.start, range.end) {
            // An event that spans days shows on each of them.
            var d = max(e.start, range.start)
            repeat {
                byDay[DayKey.of(d), default: []].append(e)
                d = DayKey.calendar.date(byAdding: .day, value: 1, to: DayKey.calendar.startOfDay(for: d))!
            } while d < min(e.end, range.end)
        }
        events = byDay
    }

    /// Timed events starting within the next day, read again every five minutes.
    func refreshUpcoming(at now: Date) {
        guard hasAccess, !isPreview, now.timeIntervalSince(upcomingRead) > 300 else { return }
        watch()
        upcomingRead = now
        upcoming = read(now, now.addingTimeInterval(86400)).filter { !$0.isAllDay && $0.start > now }
    }

    /// When the day is taken, without what for; nil without access.
    func busy(on day: String) -> [(start: Date, end: Date)]? {
        guard EKEventStore.authorizationStatus(for: .event) == .fullAccess, !isPreview, let noon = DayKey.date(day), let d = DayKey.calendar.dateInterval(of: .day, for: noon) else { return nil }
        return read(d.start, d.end).filter { !$0.isAllDay }.map { (max($0.start, d.start), min($0.end, d.end)) }
    }

    private func read(_ from: Date, _ to: Date) -> [Event] {
        store.events(matching: store.predicateForEvents(withStart: from, end: to, calendars: nil)).map { e in
            Event(id: (e.eventIdentifier ?? "") + "\(e.startDate.timeIntervalSince1970)", title: e.title ?? "من غير اسم", start: e.startDate, end: e.endDate, isAllDay: e.isAllDay,
                  color: Color(nsColor: e.calendar?.color ?? .systemBlue),
                  link: Self.callLink([e.url?.absoluteString, e.location, e.notes].compactMap { $0 }.joined(separator: " ")))
        }
        .sorted { ($0.isAllDay ? 0 : 1, $0.start) < ($1.isAllDay ? 0 : 1, $1.start) }
    }

    static func callLink(_ text: String) -> URL? {
        let hosts = ["zoom.us", "meet.google.com", "teams.microsoft.com", "teams.live.com", "webex.com", "facetime.apple.com"]
        let found = try? NSDataDetector(types: NSTextCheckingResult.CheckingType.link.rawValue).matches(in: text, range: NSRange(text.startIndex..., in: text))
        return found?.compactMap(\.url).first { u in u.scheme == "https" && hosts.contains { u.host == $0 || u.host?.hasSuffix("." + $0) == true } }
    }

    private func watch() {
        guard observer == nil else { return }
        observer = NotificationCenter.default.addObserver(forName: .EKEventStoreChanged, object: store, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated {
                guard let self else { return }
                self.upcomingRead = .distantPast
                self.load(month: self.month)
            }
        }
    }

    func setPreview(_ e: [String: [Event]]) { events = e; hasAccess = true; isPreview = true }
    func setPreview(upcoming e: [Event]) { upcoming = e; isPreview = true }
}

private func arabic(_ format: String, _ id: Calendar.Identifier = .gregorian) -> DateFormatter {
    let f = DateFormatter()
    f.locale = Locale(identifier: "ar_EG@numbers=latn")
    f.calendar = Calendar(identifier: id)
    f.dateFormat = format
    return f
}
private let monthTitle = arabic("MMMM yyyy"), hijriMonth = arabic("MMMM yyyy", .islamicUmmAlQura), dayTitle = arabic("EEEE d MMMM"), hijriDay = arabic("d MMMM", .islamicUmmAlQura)

struct CalendarView: View {
    let model: AppModel
    @State private var month = Date()
    @State private var selected = ""
    @State private var title = ""

    private var day: String { selected.isEmpty ? model.today : selected }

    var body: some View {
        HStack(spacing: 24) {
            grid.frame(width: 380)
            Rule()
            agenda
            if !model.calendar.hasAccess { Rule(); access.frame(width: 200) }
        }
        .onAppear { month = model.now; model.calendar.load(month: month) }
        .onChange(of: month) { _, m in model.calendar.load(month: m) }
    }

    private var grid: some View {
        VStack(spacing: 2) {
            HStack(spacing: 6) {
                Text(verbatim: monthTitle.string(from: month)).font(.ui(size: 13, weight: .bold))
                Text(verbatim: hijriMonth.string(from: HijriDay.shifted(month, by: model.prefs.hijriShift))).font(.ui(size: 10.5)).foregroundStyle(Color.ink2)
                Spacer()
                IconButton(symbol: "chevron.right", label: "الشهر اللي فات", size: 10, frame: 20) { step(-1) }
                IconButton(symbol: "circle.fill", label: "النهارده", size: 6, frame: 20) { month = model.now; selected = "" }
                IconButton(symbol: "chevron.left", label: "الشهر الجاي", size: 10, frame: 20) { step(1) }
            }
            HStack(spacing: 0) {
                ForEach(["س", "ح", "ن", "ث", "ر", "خ", "ج"], id: \.self) { Text($0).font(.ui(size: 9.5, weight: .medium)).foregroundStyle(Color.ink2).frame(maxWidth: .infinity) }
            }
            ForEach(Array(MonthGrid.weeks(containing: month).enumerated()), id: \.offset) { _, week in
                HStack(spacing: 0) {
                    ForEach(week.indices, id: \.self) { i in
                        if let d = week[i] { cell(d) } else { Color.clear.frame(maxWidth: .infinity, maxHeight: .infinity) }
                    }
                }
            }
        }
    }

    private func cell(_ d: String) -> some View {
        let isToday = d == model.today, isSelected = d == day
        let busy = model.calendar.events[d] != nil || (model.records.tasks + model.reminders.tasks).contains { $0.day == d && !$0.isDone }
        return Button { selected = d } label: {
            Text(verbatim: "\(Int(d.suffix(2)) ?? 0)")
                .font(.ui(size: 11.5, weight: isToday || isSelected ? .bold : .medium)).monospacedDigit()
                .foregroundStyle(isToday ? Color.onAccent : .ink)
                .frame(width: 34).frame(maxHeight: 27)
                .background(isToday ? model.sky : isSelected ? .raised : .clear, in: Capsule())
                .overlay(alignment: .trailing) { if busy { Circle().fill(isToday ? Color.onAccent : model.sky).frame(width: 4, height: 4).padding(.trailing, 3) } }
                .frame(maxWidth: .infinity, maxHeight: .infinity).contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityLabel(DayKey.date(d).map { dayTitle.string(from: $0) } ?? d)
        .accessibilityValue(busy ? "فيه مواعيد" : "")
        .accessibilityAddTraits(isSelected ? .isSelected : [])
    }

    private func step(_ n: Int) { month = DayKey.calendar.date(byAdding: .month, value: n, to: DayKey.calendar.dateInterval(of: .month, for: month)!.start)! }

    private var agenda: some View {
        let date = DayKey.date(day) ?? model.now
        let events = model.calendar.events[day] ?? [], tasks = (model.records.tasks + model.reminders.tasks).filter { $0.day == day }
        return VStack(alignment: .leading, spacing: 7) {
            HStack(spacing: 7) {
                Text(verbatim: dayTitle.string(from: date)).font(.ui(size: 13, weight: .bold))
                Text(verbatim: hijriDay.string(from: HijriDay.shifted(date, by: model.prefs.hijriShift))).font(.ui(size: 11, weight: .medium)).foregroundStyle(model.sky)
                Spacer()
                if model.calendar.hasAccess {
                    IconButton(symbol: "calendar.badge.plus", label: "افتح تطبيق Calendar", size: 13, frame: 24) {
                        NSWorkspace.shared.open(URL(fileURLWithPath: "/System/Applications/Calendar.app"))
                    }
                }
            }
            if events.isEmpty, tasks.isEmpty {
                Text("مفيش حاجة في اليوم ده").font(.ui(size: 12)).foregroundStyle(Color.ink2).frame(maxWidth: .infinity, maxHeight: .infinity)
            } else {
                ScrollView(showsIndicators: false) {
                    VStack(spacing: 3) {
                        ForEach(events) { row($0) }
                        ForEach(tasks) { t in
                            HStack(spacing: 7) {
                                Button { model.toggleTask(t) } label: {
                                    Image(systemName: t.isDone ? "checkmark.circle.fill" : "circle").foregroundStyle(t.isDone ? Color.good : model.reminders.color(t) ?? .task).contentShape(Rectangle())
                                }
                                .buttonStyle(.plain).accessibilityLabel(t.isDone ? "رجّعها" : "خلصت").accessibilityValue(t.title)
                                Text(t.title).lineLimit(1).strikethrough(t.isDone)
                                Spacer()
                                if let r = AppModel.timeRange(t) { Text(verbatim: r).monospacedDigit().foregroundStyle(Color.ink2) }
                            }
                            .font(.ui(size: 12.5, weight: .medium)).frame(height: 24)
                        }
                    }
                }
            }
            TextField("تاسك في اليوم ده، واضغط Enter", text: $title)
                .textFieldStyle(.plain).font(.ui(size: 12)).padding(.horizontal, 10).frame(height: 25)
                .background(Color.raised, in: Capsule())
                .onSubmit { model.addTask(title, start: nil, end: nil, day: day); title = "" }
        }
    }

    private func row(_ e: CalendarService.Event) -> some View {
        HStack(spacing: 8) {
            Capsule().fill(e.color).frame(width: 4, height: 18)
            Text(e.title).lineLimit(1).foregroundStyle(e.end < model.now ? Color.ink2 : .ink)
            Spacer()
            if let link = e.link { Button("ادخل") { NSWorkspace.shared.open(link) }.buttonStyle(IslandButtonStyle(fill: model.sky, foreground: .onAccent, padding: 9)) }
            Text(verbatim: e.isAllDay ? "طول اليوم" : model.clock(e.start)).monospacedDigit().foregroundStyle(Color.ink2)
        }
        .font(.ui(size: 12.5, weight: .medium)).frame(height: 24)
        .accessibilityElement(children: .combine)
    }

    private var access: some View {
        let denied = model.calendar.isDenied
        return VStack(spacing: 9) {
                Image(systemName: "calendar").font(.ui(size: 22)).foregroundStyle(model.sky)
                Text(denied ? "الإذن مقفول من إعدادات الماك" : "اعرض مواعيدك من تطبيق Calendar هنا").font(.ui(size: 12)).multilineTextAlignment(.center)
                Button(denied ? "افتح الإعدادات" : "اسمح بالوصول") {
                    if denied { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Calendars")!) }
                    else { model.calendar.requestAccess() }
                }
                .buttonStyle(IslandButtonStyle(fill: model.sky, foreground: .onAccent)).font(.ui(size: 12, weight: .bold))
            }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}
