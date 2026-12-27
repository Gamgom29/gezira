import GeziraCore
import SwiftUI

/// Today on the horizon: what is next, the prayers on the line and the tasks under it.
struct HomeView: View {
    let model: AppModel

    private func shows(_ w: HomeWidget) -> Bool { !model.prefs.hiddenWidgets.contains(w) }

    var body: some View {
        if let page = model.reading {
            Ground(model: model) { ReadingView(model: model, page: page) }
        } else if model.showsWeek {
            Ground(model: model) { WeekView(model: model) }
        } else {
            let line = model.scene.horizon
            ZStack(alignment: .top) {
                HStack(alignment: .top) {
                    if shows(.worship) { NextPrayer(model: model) }
                    Spacer()
                    if shows(.clock) { ClockFace(prefs: model.prefs, date: model.now, sky: model.sky).frame(height: 84).fixedSize(horizontal: true, vertical: false) }
                }
                .padding(.horizontal, 30).padding(.top, model.notch.height + 14)
                DayTrack(model: model, line: line, showsTasks: shows(.tasks))
                if shows(.reading) { ReadingLine(model: model).padding(.top, line - 40) }
                Below(model: model, line: line) {
                    if shows(.music) { NowPlaying(model: model) }
                    if shows(.habits) { HabitDots(model: model) }
                    IconButton(symbol: "chart.xyaxis.line", label: "الأسبوع", size: 13, frame: 28) { model.showsWeek = true }
                }
            }
        }
    }
}

/// The big words in the sky.
struct Hero: View {
    let title: String
    let detail: String
    var size: CGFloat = 36
    var body: some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(title).font(.ui(size: size, weight: .bold)).lineLimit(1).minimumScaleFactor(0.6)
            Text(verbatim: detail).font(.ui(size: 15, weight: .medium)).foregroundStyle(Color.ink2).monospacedDigit().lineLimit(1)
        }
        .accessibilityElement(children: .combine)
    }
}

private struct NextPrayer: View {
    let model: AppModel
    var body: some View {
        if model.isCalling, let p = model.schedule.today.moments.last(where: { $0.date <= model.sunTime.addingTimeInterval(59) }) {
            Hero(title: "حان وقت \(p.prayer == .maghrib && model.ramadanDay != nil ? "الفطار" : p.name)", detail: model.clock(p.date))
        } else if let f = model.fast {
            // The prayer after it is worth a word only when it is not the same moment.
            Hero(title: "\(f.phase.title) \(f.remainingText(at: model.now))",
                 detail: model.next.date == f.end ? "\(model.next.name) \(model.clock(f.end))" : "\(model.next.name) \(model.timeToNext)", size: 30)
        } else {
            Hero(title: model.next.name, detail: model.timeToNext)
        }
    }
}

/// Prayer names and times under their marks on the line.
struct PrayerLabels: View {
    let model: AppModel
    let line: CGFloat
    var body: some View {
        let axis = model.axis
        ForEach(model.schedule.today.moments, id: \.prayer) { m in
            let isNext = m == model.next
            VStack(spacing: 0) {
                Text(m.name).font(.ui(size: 12.5, weight: isNext ? .bold : .medium)).foregroundStyle(isNext ? m.prayer.sky : .ink)
                Text(verbatim: model.clock(m.date, suffix: false)).font(.ui(size: 11.5, weight: .medium)).monospacedDigit().foregroundStyle(isNext ? m.prayer.sky : .ink2)
            }
            .fixedSize().position(x: axis.x(Double(AppModel.minute(m.date))), y: line + 24)
            .accessibilityElement(children: .combine)
        }
    }
}

// MARK: Tasks on the line

private struct DayTrack: View {
    let model: AppModel
    let line: CGFloat
    let showsTasks: Bool

    var body: some View {
        let axis = model.axis, tasks = DayPlan(model: model, axis: axis)
        ZStack(alignment: .topLeading) {
            if showsTasks {
                Color.clear.frame(height: 102).contentShape(Rectangle()).gesture(pick(axis)).offset(y: line - 6)
                    .help("اضغط على أي ساعة، أو اسحب على مدة، وضيف تاسك")
            }
            PrayerLabels(model: model, line: line).allowsHitTesting(false)
            if showsTasks {
                if let d = model.draft {
                    let right = axis.x(Double(d.start)), left = axis.x(Double(d.end))
                    RoundedRectangle(cornerRadius: 7, style: .continuous).fill(Color.task.opacity(0.2))
                        .overlay { RoundedRectangle(cornerRadius: 7, style: .continuous).strokeBorder(Color.task, style: StrokeStyle(lineWidth: 1.2, dash: [3, 3])) }
                        .frame(width: max(8, right - left), height: 24).offset(x: left, y: line + 45).allowsHitTesting(false)
                }
                ForEach(tasks.placed, id: \.task.id) { p in
                    TaskBlock(model: model, task: p.task, width: p.width, visible: p.visible)
                        .offset(x: p.right - p.visible, y: line + 45 + CGFloat(p.row) * 27)
                }
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }

    private func pick(_ axis: DayAxis) -> some Gesture {
        DragGesture(minimumDistance: 0)
            .onChanged { g in
                func snap(_ x: CGFloat) -> Int { Int((axis.minute(at: x) / 15).rounded()) * 15 }
                let a = snap(g.startLocation.x), b = snap(g.location.x)
                let start = min(a, b, 1425)
                model.draft = TaskDraft(start: start, end: min(1440, a == b ? start + 60 : max(a, b)))
            }
            .onEnded { _ in model.wantsTaskField += 1 }
    }
}

struct TaskDraft: Equatable { var start: Int; var end: Int }

/// Which of today's tasks fit under the line, and where.
@MainActor
struct DayPlan {
    struct Placed { let task: TaskItem; let right, width, visible: CGFloat; let row: Int }
    let placed: [Placed]
    /// Without a time, late, or with no room left under the line.
    let rest: [TaskItem]

    init(model: AppModel, axis: DayAxis) {
        let all = model.allTasks(for: model.today)
        let timed = all.filter { $0.day == model.today && $0.start != nil && $0.end != nil }.sorted { $0.start! < $1.start! }
        let font = NSFont.ui(ofSize: 12)
        let sizes = timed.map { t -> (right: CGFloat, width: CGFloat, visible: CGFloat) in
            let right = axis.x(Double(t.start!)), width = max(6, right - axis.x(Double(max(t.end!, t.start! + 5))))
            let text = (t.title as NSString).size(withAttributes: [.font: font]).width + 20
            return (right, width, max(width, min(text, 150)))
        }
        let rows = GeziraCore.rows(for: sizes.map { Double($0.right - $0.visible)...Double($0.right) }, count: 2)
        placed = zip(timed, zip(sizes, rows)).compactMap { t, p in p.1.map { Placed(task: t, right: p.0.right, width: p.0.width, visible: p.0.visible, row: $0) } }
        let shown = Set(placed.map(\.task.id))
        rest = all.filter { !shown.contains($0.id) }
    }
}

private struct TaskBlock: View {
    let model: AppModel
    let task: TaskItem
    /// The task's real length, and the room its title takes when it is shorter.
    let width, visible: CGFloat
    @State private var hovering = false

    var body: some View {
        let active = task.isActive(on: model.today, minute: model.minuteOfDay), color = active ? Color.good : model.reminders.color(task) ?? .task, isReminder = model.reminders.contains(task)
        Button { model.toggleTask(task) } label: {
            ZStack(alignment: .leading) {
                UnevenRoundedRectangle(topLeadingRadius: 2, bottomLeadingRadius: 2, bottomTrailingRadius: 7, topTrailingRadius: 7, style: .continuous)
                    .fill(color.opacity(task.isDone ? 0.12 : active ? 0.42 : 0.26)).frame(width: width)
                Rectangle().fill(color).frame(width: 2.5)
                Text(task.title).font(.ui(size: 12, weight: .semibold)).lineLimit(1).strikethrough(task.isDone).padding(.leading, 9).padding(.trailing, 5)
            }
            .frame(width: visible, height: 24, alignment: .leading)
            .opacity(task.isDone ? 0.55 : 1)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .overlay(alignment: .trailing) {
            if hovering, !isReminder {
                Button { model.removeTask(task) } label: { Image(systemName: "xmark").font(.ui(size: 8, weight: .bold)).frame(width: 17, height: 17).background(.black.opacity(0.65), in: Circle()).foregroundStyle(.white).contentShape(Circle()) }
                    .buttonStyle(.plain).padding(.trailing, 3).accessibilityLabel("امسح")
            }
        }
        .environment(\.layoutDirection, .rightToLeft)
        .onHover { hovering = $0 }
        .contextMenu { TaskMenu(model: model, task: task) }
        .help(task.title + "\n" + (AppModel.timeRange(task) ?? ""))
        .accessibilityLabel(task.title).accessibilityValue(task.isDone ? "خلصت" : AppModel.timeRange(task) ?? "")
    }
}

/// A reminder is deleted in its own app only.
private struct TaskMenu: View {
    let model: AppModel
    let task: TaskItem
    var body: some View {
        if model.reminders.contains(task) {
            Button("افتح التذكيرات") { NSWorkspace.shared.open(URL(fileURLWithPath: "/System/Applications/Reminders.app")) }
        } else {
            Button("امسح", role: .destructive) { model.removeTask(task) }
        }
    }
}

// MARK: The row at the bottom

private struct Below<End: View>: View {
    let model: AppModel
    let line: CGFloat
    @ViewBuilder let end: End

    var body: some View {
        HStack(spacing: 12) {
            if !model.prefs.hiddenWidgets.contains(.tasks) {
                TaskField(model: model)
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 14) { ForEach(DayPlan(model: model, axis: model.axis).rest) { chip($0) } }
                }
            } else { Spacer() }
            end
        }
        .frame(height: 30)
        .padding(.horizontal, 26).padding(.top, line + 106)
    }

    private func chip(_ t: TaskItem) -> some View {
        let isLate = t.day < model.today
        return Button { model.toggleTask(t) } label: {
            HStack(spacing: 5) {
                Image(systemName: t.isDone ? "checkmark.circle.fill" : "circle").foregroundStyle(t.isDone ? Color.good : isLate ? .bad : model.reminders.color(t) ?? .ink2)
                Text(t.title).lineLimit(1).strikethrough(t.isDone).foregroundStyle(t.isDone ? Color.ink2 : .ink)
            }
            .font(.ui(size: 12.5, weight: .medium)).fixedSize().frame(height: 28).contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .contextMenu { TaskMenu(model: model, task: t) }
        .help(isLate ? "متأخرة من يوم تاني" : AppModel.timeRange(t) ?? t.title)
        .accessibilityValue(t.isDone ? "خلصت" : isLate ? "متأخرة" : "لسه")
    }
}

private struct TaskField: View {
    let model: AppModel
    @State private var title = ""
    @FocusState private var focused: Bool

    var body: some View {
        HStack(spacing: 6) {
            IconButton(symbol: model.draft == nil ? "clock" : "clock.fill", label: model.draft == nil ? "حط وقت للتاسك" : "من غير وقت", frame: 24) {
                if model.draft == nil { let s = min(1380, (model.minuteOfDay + 29) / 30 * 30); model.draft = TaskDraft(start: s, end: s + 30); focused = true }
                else { model.draft = nil }
            }
            .foregroundStyle(model.draft == nil ? Color.ink2 : .task)
            if model.draft != nil {
                DatePicker("من", selection: time(\.start), displayedComponents: .hourAndMinute).labelsHidden().datePickerStyle(.field).fixedSize()
                Text(verbatim: "–").foregroundStyle(Color.ink2)
                DatePicker("إلى", selection: time(\.end), displayedComponents: .hourAndMinute).labelsHidden().datePickerStyle(.field).fixedSize()
            }
            TextField(model.draft == nil ? "تاسك جديدة، أو اضغط على ساعة في الخط" : "اكتبها واضغط Enter", text: $title)
                .textFieldStyle(.plain).focused($focused).font(.ui(size: 12.5)).onSubmit(add)
        }
        .padding(.leading, 3).padding(.trailing, 10)
        .frame(width: model.draft == nil ? 290 : 400, height: 28)
        .background(Color.raised, in: Capsule())
        .onChange(of: model.wantsTaskField) { focused = true }
        .onDisappear { model.draft = nil }
    }

    private func time(_ part: WritableKeyPath<TaskDraft, Int>) -> Binding<Date> {
        let day = DayKey.calendar.startOfDay(for: model.now)
        return Binding { day.addingTimeInterval(Double(model.draft?[keyPath: part] ?? 0) * 60) } set: { model.draft?[keyPath: part] = AppModel.minute($0) }
    }

    private func add() {
        let d = model.draft
        model.addTask(title, start: d?.start, end: d.map { $0.end > $0.start ? $0.end : min(1440, $0.start + 30) })
        title = ""
        model.draft = nil
        focused = true
    }
}

// MARK: Habits

/// Today's habits as small rings to tap.
private struct HabitDots: View {
    let model: AppModel
    var body: some View {
        let r = model.records
        if r.habits.isEmpty {
            Button("ضيف عادة") { model.openSettings(.habits) }.buttonStyle(IslandButtonStyle()).font(.ui(size: 12, weight: .semibold))
        } else {
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 7) { ForEach(r.habits) { HabitRing(model: model, habit: $0, side: 28) } }
            }
            .frame(width: CGFloat(min(5, r.habits.count)) * 35 - 7)
        }
    }
}

private struct HabitRing: View {
    let model: AppModel
    let habit: Habit
    let side: CGFloat
    var body: some View {
        let r = model.records, color = Color(hex: habit.color), done = r.habitProgress(habit, model.today), streak = r.habitStreak(habit, today: model.now)
        Button { model.records.tapHabit(habit, model.today) } label: {
            ZStack {
                Circle().fill(done >= 1 ? color : color.opacity(0.22))
                if done < 1 { ProgressRing(value: done, color: color, width: 2.5) }
                Image(systemName: done >= 1 ? "checkmark" : habit.symbol).font(.ui(size: side * 0.4, weight: .bold)).foregroundStyle(done >= 1 ? .black : .ink)
            }
            .frame(width: side, height: side).contentShape(Circle())
        }
        .buttonStyle(.plain)
        .help("\(habit.name): \(r.habitCount(habit, model.today)) من \(habit.target)" + (streak > 0 ? "، \(streak) يوم ورا بعض" : ""))
        .accessibilityLabel(habit.name).accessibilityValue("\(r.habitCount(habit, model.today)) من \(habit.target)")
    }
}

struct TightLabel: LabelStyle {
    func makeBody(configuration: Configuration) -> some View { HStack(spacing: 1) { configuration.icon; configuration.title } }
}

// MARK: The week

private struct WeekView: View {
    let model: AppModel
    var body: some View {
        let r = model.records, week = DayKey.last(7, endingAt: model.now), style = model.prefs.chartStyle
        HStack(alignment: .top, spacing: 24) {
            VStack(alignment: .leading, spacing: 10) {
                HStack {
                    Text("العادات").font(.ui(size: 15, weight: .bold))
                    Spacer()
                    Button("العادات والأهداف") { model.openSettings(.habits) }.buttonStyle(IslandButtonStyle()).font(.ui(size: 12, weight: .semibold))
                }
                ScrollView(showsIndicators: false) {
                    LazyVGrid(columns: [GridItem(.flexible(), spacing: 24), GridItem(.flexible())], spacing: 10) { ForEach(r.habits) { row($0, week) } }
                }
            }
            Rule()
            ForEach([("التاسكس", Color.task, week.map(r.taskProgress)), ("الصلاة", model.sky, week.map(r.worshipProgress))], id: \.0) { name, color, values in
                WeekSummary(name: name, values: values, days: week, color: color, style: style).frame(width: 150)
            }
            VStack {
                Button("النهارده") { model.showsWeek = false }.buttonStyle(IslandButtonStyle()).font(.ui(size: 12, weight: .semibold))
                Spacer()
            }
        }
    }

    private func row(_ h: Habit, _ week: [String]) -> some View {
        let r = model.records, color = Color(hex: h.color), streak = r.habitStreak(h, today: model.now)
        return HStack(spacing: 10) {
            HabitRing(model: model, habit: h, side: 34)
            VStack(alignment: .leading, spacing: 0) {
                Text(h.name).font(.ui(size: 13, weight: .semibold)).lineLimit(1)
                HStack(spacing: 5) {
                    Text(verbatim: "\(r.habitCount(h, model.today))/\(h.target)").monospacedDigit()
                    if streak > 0 { Label("\(streak)", systemImage: "flame.fill").labelStyle(TightLabel()).foregroundStyle(color) }
                }
                .font(.ui(size: 11.5, weight: .medium)).foregroundStyle(Color.ink2)
            }
            Spacer(minLength: 4)
            WeekChart(values: week.map { r.habitProgress(h, $0) }, days: week, style: model.prefs.chartStyle, color: color).frame(width: 110, height: 42)
        }
        .frame(height: 46)
    }
}

/// Today's share, the week's average and the week's chart.
struct WeekSummary: View {
    let name: String
    let values: [Double]
    let days: [String]
    let color: Color
    let style: ChartStyle
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(name).font(.ui(size: 15, weight: .bold))
            Text(verbatim: "النهارده \u{2066}\(percent(values.last ?? 0))\u{2069}، والأسبوع \u{2066}\(percent(values.reduce(0, +) / Double(max(1, values.count))))\u{2069}")
                .font(.ui(size: 11.5)).foregroundStyle(Color.ink2).monospacedDigit().lineLimit(1).minimumScaleFactor(0.8)
            WeekChart(values: values, days: days, style: style, color: color).frame(maxHeight: .infinity)
        }
    }
    private func percent(_ v: Double) -> String { "\(Int((v * 100).rounded()))%" }
}

// MARK: Prayer page

/// The same horizon, with every prayer and its sunnah to tick under its own time.
struct PrayerPage: View {
    let model: AppModel

    var body: some View {
        let line = model.scene.horizon, r = model.records, day = model.today, week = DayKey.last(7, endingAt: model.now)
        ZStack(alignment: .top) {
            HStack(alignment: .top) {
                NextPrayer(model: model)
                Spacer()
                WeekSummary(name: model.city.name, values: week.map(r.worshipProgress), days: week, color: model.sky, style: model.prefs.chartStyle)
                    .frame(width: 170, height: 104)
            }
            .padding(.horizontal, 30).padding(.top, model.notch.height + 14)

            ZStack(alignment: .topLeading) {
                PrayerLabels(model: model, line: line)
                ForEach(Prayer.obligatory, id: \.self) { p in ticks(p.recordID, p.name, p).position(x: x(model.schedule.today[p]), y: line + 69) }
                VStack(spacing: 0) {
                    Text("الضحى").font(.ui(size: 12.5, weight: .medium))
                    Text(verbatim: "بعد \u{2066}\(model.clock(duha, suffix: false))\u{2069}").font(.ui(size: 11.5)).foregroundStyle(Color.ink2).monospacedDigit()
                }
                .fixedSize().position(x: duhaX, y: line + 24)
                ticks(Records.duha, "الضحى", nil).position(x: duhaX, y: line + 69)
            }
            .environment(\.layoutDirection, .leftToRight)

            HStack(spacing: 16) {
                Text(verbatim: "الرواتب \(r.sunnahRakaas(day)) من 12").font(.ui(size: 12.5, weight: .semibold)).monospacedDigit().fixedSize()
                ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 16) { ForEach(r.extras) { extra($0) } } }
                Button("اقرا الأذكار") { model.read(.adhkar(model.dueAdhkar ?? .prayer)) }.buttonStyle(IslandButtonStyle()).font(.ui(size: 12, weight: .semibold))
            }
            .frame(height: 28).padding(.horizontal, 30).padding(.top, line + 108)
        }
    }

    /// Duha starts about a quarter of an hour after sunrise; its place is the middle of the morning.
    private var duha: Date { model.schedule.today[.sunrise].addingTimeInterval(15 * 60) }
    private var duhaX: CGFloat { (x(model.schedule.today[.sunrise]) + x(model.schedule.today[.dhuhr])) / 2 }
    private func x(_ d: Date) -> CGFloat { model.axis.x(Double(AppModel.minute(d))) }

    private func ticks(_ id: String, _ name: String, _ prayer: Prayer?) -> some View {
        let on = model.records.isDone(id, model.today)
        return VStack(spacing: 5) {
            Button { model.records.toggleWorship(id, model.today) } label: {
                Image(systemName: on ? "checkmark.circle.fill" : "circle").font(.ui(size: 23, weight: .regular)).foregroundStyle(on ? model.sky : .ink)
                    .frame(width: 60, height: 28).contentShape(Rectangle())
            }
            .buttonStyle(.plain).accessibilityLabel(name).accessibilityAddTraits(.isToggle).accessibilityValue(on ? "صليتها" : "لسه")
            HStack(spacing: 3) {
                ForEach(Sunnah.all.filter { prayer != nil && $0.prayer == prayer }) { s in
                    let done = model.records.isDone(s.id, model.today)
                    Button { model.records.toggleWorship(s.id, model.today) } label: {
                        Text(verbatim: "+\(s.rakaas)").font(.ui(size: 11, weight: .bold)).monospacedDigit().foregroundStyle(done ? Color.onAccent : .ink)
                            .frame(width: 28, height: 19).background(done ? model.sky : .raised, in: Capsule()).contentShape(Capsule())
                    }
                    .buttonStyle(.plain).help(s.name).accessibilityLabel(s.name).accessibilityValue(done ? "خلصت" : "لسه")
                }
            }
            .frame(height: 19)
        }
        .environment(\.layoutDirection, .rightToLeft)
    }

    private func extra(_ e: ExtraWorship) -> some View {
        let on = model.records.isDone(e.id, model.today)
        return Button { model.records.toggleWorship(e.id, model.today) } label: {
            HStack(spacing: 5) { Image(systemName: on ? "checkmark.circle.fill" : "circle").foregroundStyle(on ? model.sky : .ink2); Text(e.name) }
                .font(.ui(size: 12.5, weight: .medium)).fixedSize().frame(height: 28).contentShape(Rectangle())
        }
        .buttonStyle(.plain).accessibilityAddTraits(.isToggle).accessibilityValue(on ? "خلصت" : "لسه")
    }
}

// MARK: Clock

struct ClockFace: View {
    let prefs: Preferences
    var style: ClockStyle?
    let date: Date
    let sky: Color

    private var moon: Date { HijriDay.shifted(date, by: prefs.hijriShift) }
    private var accent: Color { prefs.clockColor == 0 ? sky : Color(hex: prefs.clockColor) }
    private var design: Font.Design {
        switch prefs.clockFont { case .standard: .default; case .rounded: .rounded; case .serif: .serif; case .mono: .monospaced }
    }
    private func font(_ size: CGFloat, _ weight: Font.Weight = .semibold) -> Font { .ui(size: size, weight: weight, design: design) }

    private static func formatter(_ format: String, hijri: Bool = false) -> DateFormatter {
        let f = DateFormatter()
        f.locale = Locale(identifier: "ar_EG@numbers=latn")
        f.calendar = Calendar(identifier: hijri ? .islamicUmmAlQura : .gregorian)
        f.dateFormat = format
        return f
    }
    private static let weekday = formatter("EEEE"), dayMonth = formatter("d MMMM"), month = formatter("MMMM"), day = formatter("d")
    private static let hijri = formatter("d MMMM yyyy", hijri: true), hijriDay = formatter("d", hijri: true), hijriMonth = formatter("MMMM", hijri: true), hijriYear = formatter("yyyy", hijri: true)

    var body: some View {
        let c = DayKey.calendar.dateComponents([.hour, .minute, .second], from: date)
        let h = c.hour!, m = c.minute!, s = c.second!
        let half = h < 12 ? "ص" : "م", time = AppModel.clock(minutes: h * 60 + m, suffix: false)
        let style = self.style ?? prefs.clockStyle
        VStack(alignment: .leading, spacing: 3) {
            switch style {
            case .digits:
                HStack(alignment: .firstTextBaseline, spacing: 3) { Text(verbatim: time).font(font(32)); Text(half).font(font(13)).foregroundStyle(Color.ink2) }
                fullDate
            case .stacked:
                HStack(spacing: 10) {
                    VStack(spacing: -7) {
                        Text(verbatim: String(format: "%02d", h % 12 == 0 ? 12 : h % 12)).font(font(34, .bold))
                        Text(verbatim: String(format: "%02d", m)).font(font(34, .bold)).foregroundStyle(accent)
                    }
                    side(half)
                }
            case .analog, .minimal, .numbered:
                HStack(spacing: 8) { Dial(hour: h, minute: m, second: s, style: style, accent: accent).frame(width: 64, height: 64); side(half) }
            case .ring:
                HStack(spacing: 8) {
                    ZStack {
                        ProgressRing(value: (Double(h % 12) + Double(m) / 60) / 12, color: accent, width: 5)
                        ProgressRing(value: Double(m) / 60, color: accent.opacity(0.5), width: 2).padding(7)
                        Text(verbatim: time).font(font(13))
                    }
                    .frame(width: 64, height: 64)
                    side(half)
                }
            case .spoken:
                Text(ArabicText.spokenTime(hour: h, minute: m)).font(font(18, .bold)).lineLimit(2).fixedSize(horizontal: false, vertical: true)
                fullDate
            case .flip:
                HStack(spacing: 4) { flap(h % 12 == 0 ? 12 : h % 12); flap(m) }.environment(\.layoutDirection, .leftToRight)
                fullDate
            case .bigDate:
                HStack(spacing: 8) {
                    Text(verbatim: Self.day.string(from: date)).font(font(46, .bold)).foregroundStyle(accent)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(Self.weekday.string(from: date)).font(font(13)); Text(Self.month.string(from: date)).font(.ui(size: 11)).foregroundStyle(Color.ink2)
                        Text(verbatim: "\(time) \(half)").font(font(12))
                    }
                }
            case .hijri:
                HStack(spacing: 8) {
                    Text(verbatim: Self.hijriDay.string(from: moon)).font(font(46, .bold)).foregroundStyle(accent)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(Self.hijriMonth.string(from: moon)).font(font(13)); Text(verbatim: Self.hijriYear.string(from: moon) + " هـ").font(.ui(size: 11)).foregroundStyle(Color.ink2)
                        Text(verbatim: "\(time) \(half)").font(font(12))
                    }
                }
                fullDate
            case .terminal:
                HStack(spacing: 6) {
                    Text(verbatim: ">").foregroundStyle(accent); Text(verbatim: String(format: "%02d:%02d", h, m))
                }
                .font(.ui(size: 24, weight: .semibold, design: .monospaced)).environment(\.layoutDirection, .leftToRight)
                Text(verbatim: DayKey.of(date)).font(.ui(size: 11, design: .monospaced)).foregroundStyle(Color.ink2)
            }
            Spacer(minLength: 0)
            if style != .hijri {
                Text(verbatim: Self.hijri.string(from: moon) + " هـ").font(.ui(size: 11.5, weight: .semibold)).foregroundStyle(accent)
            }
        }
        .monospacedDigit().lineLimit(2).minimumScaleFactor(0.7)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(time) \(half)، \(Self.weekday.string(from: date)) \(Self.dayMonth.string(from: date))")
    }

    private var fullDate: some View {
        Text(verbatim: Self.weekday.string(from: date) + "، " + Self.dayMonth.string(from: date)).font(.ui(size: 11)).foregroundStyle(Color.ink2).lineLimit(1)
    }
    private func side(_ half: String) -> some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(Self.weekday.string(from: date)).font(.ui(size: 12, weight: .semibold))
            Text(verbatim: Self.dayMonth.string(from: date)).font(.ui(size: 10.5)).foregroundStyle(Color.ink2)
            Text(half).font(.ui(size: 11, weight: .bold)).foregroundStyle(accent)
        }
        .lineLimit(1).minimumScaleFactor(0.7)
    }
    private func flap(_ n: Int) -> some View {
        Text(verbatim: String(format: "%02d", n)).font(font(26, .bold)).frame(width: 46, height: 46)
            .background(Color.raised, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
            .overlay { Rectangle().fill(Color.black.opacity(0.45)).frame(height: 1) }
    }
}

private struct Dial: View {
    let hour: Int, minute: Int, second: Int
    let style: ClockStyle
    let accent: Color
    var body: some View {
        GeometryReader { g in
            let r = min(g.size.width, g.size.height) / 2, c = CGPoint(x: g.size.width / 2, y: g.size.height / 2)
            ZStack {
                Circle().fill(Color.raised)
                switch style {
                case .numbered:
                    ForEach(1..<13) { n in
                        Text("\(n)").font(.ui(size: n % 3 == 0 ? 9.5 : 7.5, weight: n % 3 == 0 ? .bold : .regular)).foregroundStyle(n % 3 == 0 ? Color.ink : .ink2)
                            .position(at(Double(n) / 12, r * 0.8, c))
                    }
                case .minimal: ForEach(0..<4) { n in Circle().fill(Color.ink2).frame(width: 3, height: 3).position(at(Double(n) / 4, r * 0.82, c)) }
                default:
                    ForEach(0..<60) { n in
                        Path { p in p.move(to: at(Double(n) / 60, r * (n % 5 == 0 ? 0.8 : 0.88), c)); p.addLine(to: at(Double(n) / 60, r * 0.94, c)) }
                            .stroke(n % 15 == 0 ? Color.ink : .ink2, lineWidth: n % 5 == 0 ? 1.4 : 0.6)
                    }
                }
                hand((Double(hour % 12) + Double(minute) / 60) / 12, r * 0.5, 3, .ink, c)
                hand((Double(minute) + Double(second) / 60) / 60, r * 0.74, 2, .ink, c)
                if style != .minimal { hand(Double(second) / 60, r * 0.8, 1, accent, c) }
                Circle().fill(accent).frame(width: 5, height: 5)
            }
        }
        .environment(\.layoutDirection, .leftToRight)
    }
    private func at(_ turn: Double, _ r: CGFloat, _ c: CGPoint) -> CGPoint {
        CGPoint(x: c.x + r * sin(turn * 2 * .pi), y: c.y - r * cos(turn * 2 * .pi))
    }
    private func hand(_ turn: Double, _ length: CGFloat, _ width: CGFloat, _ color: Color, _ c: CGPoint) -> some View {
        Path { p in p.move(to: c); p.addLine(to: at(turn, length, c)) }.stroke(color, style: StrokeStyle(lineWidth: width, lineCap: .round))
    }
}
