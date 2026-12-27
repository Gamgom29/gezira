import Foundation

extension TaskItem {
    /// A reminder as a task of the day: half an hour long, because reminders have no end. Nil when it does not belong here:
    /// no date, or late by more than a week.
    public static func reminder(id: UUID, title: String, due: DateComponents?, isDone: Bool, today: String) -> TaskItem? {
        guard let due, let date = (due.calendar ?? DayKey.calendar).date(from: due) else { return nil }
        var t = TaskItem(title: title, day: DayKey.of(date), isDone: isDone)
        t.id = id
        if due.hour != nil {
            let c = DayKey.calendar.dateComponents([.hour, .minute], from: date)
            t.start = c.hour! * 60 + c.minute!
            t.end = min(1440, t.start! + 30)
        }
        // Ticked today, whenever it was due.
        if isDone, t.day < today { t.day = today; t.start = nil; t.end = nil }
        guard let now = DayKey.date(today), let oldest = DayKey.calendar.date(byAdding: .day, value: -7, to: now), t.day >= DayKey.of(oldest) else { return nil }
        return t
    }
}
