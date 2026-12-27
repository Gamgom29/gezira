import AppKit
import EventKit
import GeziraCore
import Observation
import SwiftUI

/// Reads and ticks the reminders of the Mac's own Reminders app. They stay there: nothing is copied, and nothing is deleted from here.
@MainActor @Observable
final class RemindersService {
    struct List: Identifiable, Equatable { let id: String; let title: String; let color: Color; let canAdd: Bool }

    private(set) var tasks: [TaskItem] = []
    private(set) var lists: [List] = []
    private(set) var hasAccess = EKEventStore.authorizationStatus(for: .reminder) == .fullAccess
    var isDenied: Bool { [.denied, .restricted].contains(EKEventStore.authorizationStatus(for: .reminder)) }

    @ObservationIgnored private var origin: [UUID: (item: String, color: Color)] = [:]
    @ObservationIgnored private lazy var store = EKEventStore()
    @ObservationIgnored private var observer: Any?
    @ObservationIgnored private var isPreview = false
    @ObservationIgnored private var settings: (isOn: Bool, hidden: Set<String>) = (false, [])
    /// Answers can arrive out of order; only the last question counts.
    @ObservationIgnored private var question = 0

    func contains(_ t: TaskItem) -> Bool { origin[t.id] != nil }
    func color(_ t: TaskItem) -> Color? { origin[t.id]?.color }

    func requestAccess(_ done: @escaping () -> Void) {
        Task {
            NSApp.activate(ignoringOtherApps: true)
            hasAccess = (try? await store.requestFullAccessToReminders()) ?? false
            done()
        }
    }

    func load(isOn: Bool, hidden: Set<String>) {
        settings = (isOn, hidden)
        reload()
    }

    private func reload() {
        guard !isPreview else { return }
        question += 1
        hasAccess = EKEventStore.authorizationStatus(for: .reminder) == .fullAccess
        guard settings.isOn, hasAccess else { tasks = []; origin = [:]; lists = []; return }
        if observer == nil {
            observer = NotificationCenter.default.addObserver(forName: .EKEventStoreChanged, object: store, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.reload() }
            }
        }
        let calendars = store.calendars(for: .reminder)
        lists = calendars.map { List(id: $0.calendarIdentifier, title: $0.title, color: Color(nsColor: $0.color ?? .systemOrange), canAdd: $0.allowsContentModifications) }
        let shown = calendars.filter { !settings.hidden.contains($0.calendarIdentifier) }
        // An empty list would mean every list.
        guard !shown.isEmpty else { tasks = []; origin = [:]; return }
        let c = DayKey.calendar, now = Date(), start = c.startOfDay(for: now), asked = question
        func day(_ n: Int) -> Date { c.date(byAdding: .day, value: n, to: start)! }
        let open = store.predicateForIncompleteReminders(withDueDateStarting: day(-7), ending: day(62), calendars: shown)
        let done = store.predicateForCompletedReminders(withCompletionDateStarting: start, ending: day(1), calendars: shown)
        Task {
            let found = await fetch(open) + fetch(done)
            guard asked == question else { return }
            var items: [TaskItem] = [], from: [UUID: (item: String, color: Color)] = [:]
            for r in found {
                let id = UUID(uuidString: r.calendarItemIdentifier) ?? UUID()
                guard from[id] == nil, let t = TaskItem.reminder(id: id, title: r.title ?? "من غير اسم", due: r.dueDateComponents, isDone: r.isCompleted, today: DayKey.of(now)) else { continue }
                items.append(t)
                from[id] = (r.calendarItemIdentifier, Color(nsColor: r.calendar?.color ?? .systemOrange))
            }
            origin = from
            if tasks != items { tasks = items }
        }
    }

    private func fetch(_ p: NSPredicate) async -> [EKReminder] {
        await withCheckedContinuation { c in store.fetchReminders(matching: p) { c.resume(returning: $0 ?? []) } }
    }

    func toggle(_ t: TaskItem) {
        guard let from = origin[t.id], let i = tasks.firstIndex(where: { $0.id == t.id }) else { return }
        if !isPreview {
            guard let r = store.calendarItem(withIdentifier: from.item) as? EKReminder else { reload(); return }
            r.isCompleted = !t.isDone
            do { try store.save(r, commit: true) } catch { NSLog("Gezira: ticking a reminder failed: \(error)"); store.reset(); reload(); return }
        }
        // Shown at once; the store's own change notice brings the rest.
        tasks[i].isDone.toggle()
    }

    /// False when it could not be saved, so that the task is not lost.
    func add(_ title: String, day: String, start: Int?, to list: String) -> Bool {
        guard hasAccess, !isPreview, let calendar = store.calendar(withIdentifier: list), calendar.allowsContentModifications, let date = DayKey.date(day) else { return false }
        let r = EKReminder(eventStore: store), c = DayKey.calendar
        r.title = title
        r.calendar = calendar
        var due = c.dateComponents([.year, .month, .day], from: date)
        if let start {
            due.hour = start / 60; due.minute = start % 60
            // The Reminders app announces it, as if it was written there.
            if let at = c.date(from: due) { r.addAlarm(EKAlarm(absoluteDate: at)) }
        }
        r.dueDateComponents = due
        do { try store.save(r, commit: true) } catch { NSLog("Gezira: saving a reminder failed: \(error)"); store.reset(); return false }
        reload()
        return true
    }

    func setPreview(_ items: [(TaskItem, Color)], lists: [List]) {
        isPreview = true; hasAccess = true
        tasks = items.map(\.0); self.lists = lists
        origin = Dictionary(uniqueKeysWithValues: items.map { ($0.0.id, ("", $0.1)) })
    }
}
