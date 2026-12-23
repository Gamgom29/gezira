import GeziraCore
import SwiftUI

struct HomeView: View {
    let model: AppModel

    var body: some View {
        let shown = HomeWidget.allCases.filter { !model.prefs.hiddenWidgets.contains($0) }
        if shown.isEmpty {
            Button("اختار اللي يظهر هنا من الإعدادات") { model.openSettings(.general) }.buttonStyle(IslandButtonStyle())
        }
        GeometryReader { geo in
            let total = shown.reduce(0) { $0 + $1.weight }
            let room = geo.size.width - 8 * CGFloat(max(0, shown.count - 1))
            HStack(spacing: 8) {
                ForEach(shown, id: \.self) { w in
                    Group {
                        switch w {
                        case .habits: HabitsCard(model: model)
                        case .tasks: TasksCard(model: model)
                        case .worship: WorshipCard(model: model)
                        case .clock: Card { ClockFace(prefs: model.prefs, date: model.now, sky: model.sky) }
                        case .music: MiniPlayer(model: model)
                        }
                    }
                    .frame(width: room * w.weight / total)
                }
            }
        }
    }
}

// MARK: Habits

struct HabitsCard: View {
    let model: AppModel
    var body: some View {
        let r = model.records, week = DayKey.last(7, endingAt: model.now)
        Card {
            VStack(alignment: .leading, spacing: 4) {
                HStack {
                    CardTitle("العادات", "checkmark.seal.fill")
                    Spacer()
                    Text(verbatim: "\(r.habits.filter { r.habitProgress($0, model.today) >= 1 }.count)/\(r.habits.count)")
                        .font(.system(size: 12, weight: .semibold)).foregroundStyle(Color.ink2).monospacedDigit()
                }
                if r.habits.isEmpty {
                    Button("ضيف عادة") { model.openSettings(.habits) }.buttonStyle(IslandButtonStyle())
                        .font(.system(size: 12, weight: .semibold)).frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    ScrollView(showsIndicators: false) {
                        VStack(spacing: 3) {
                            ForEach(r.habits) { h in row(h, week) }
                        }
                    }
                }
            }
        }
    }

    private func row(_ h: Habit, _ week: [String]) -> some View {
        let r = model.records, color = Color(hex: h.color)
        let done = r.habitProgress(h, model.today), streak = r.habitStreak(h, today: model.now)
        return HStack(spacing: 8) {
            Button { model.records.tapHabit(h, model.today) } label: {
                ZStack {
                    Circle().fill(done >= 1 ? color : color.opacity(0.18))
                    if done < 1 { ProgressRing(value: done, color: color, width: 2.5) }
                    Image(systemName: done >= 1 ? "checkmark" : h.symbol).font(.system(size: 12, weight: .bold))
                        .foregroundStyle(done >= 1 ? .black : color)
                }
                .frame(width: 31, height: 31).contentShape(Circle())
            }
            .buttonStyle(.plain)
            .accessibilityLabel(h.name).accessibilityValue("\(r.habitCount(h, model.today)) من \(h.target)")
            VStack(alignment: .leading, spacing: 0) {
                Text(h.name).font(.system(size: 12, weight: .semibold)).lineLimit(1)
                HStack(spacing: 4) {
                    Text(verbatim: "\(r.habitCount(h, model.today))/\(h.target)").monospacedDigit()
                    if streak > 0 { Label("\(streak)", systemImage: "flame.fill").labelStyle(TightLabel()).foregroundStyle(color) }
                }
                .font(.system(size: 10.5, weight: .medium)).foregroundStyle(Color.ink2)
            }
            Spacer(minLength: 4)
            WeekChart(values: week.map { r.habitProgress(h, $0) }, days: week, style: model.prefs.chartStyle, color: color)
                .frame(width: 84, height: 35)
        }
        .frame(height: 37)
    }
}

struct TightLabel: LabelStyle {
    func makeBody(configuration: Configuration) -> some View { HStack(spacing: 1) { configuration.icon; configuration.title } }
}

/// Ring with today's share, the week's average, and the week's line.
private struct Progress: View {
    let today: Double
    let week: [Double]
    let days: [String]
    let color: Color
    let style: ChartStyle
    var body: some View {
        VStack(spacing: 6) {
            HStack(spacing: 7) {
                ProgressRing(value: today, color: color, width: 6).frame(width: 40, height: 40)
                VStack(alignment: .leading, spacing: 0) {
                    Text(verbatim: "\(Int((today * 100).rounded()))%").font(.system(size: 16, weight: .bold, design: .rounded)).foregroundStyle(color)
                    Text(verbatim: "الأسبوع \u{2066}\(Int((week.reduce(0, +) / Double(max(1, week.count)) * 100).rounded()))%\u{2069}").font(.system(size: 10)).foregroundStyle(Color.ink2)
                }
                .monospacedDigit().fixedSize()
            }
            WeekChart(values: week, days: days, style: style, color: color)
        }
        .frame(width: 112)
    }
}

// MARK: Tasks

struct TasksCard: View {
    let model: AppModel
    @State private var title = ""
    @State private var timed = false
    @State private var from = Date()
    @State private var to = Date()
    @State private var hovered: UUID?
    @FocusState private var focused: Bool

    var body: some View {
        let r = model.records, list = r.tasks(for: model.today), week = DayKey.last(7, endingAt: model.now)
        let mine = list.filter { $0.day == model.today }
        Card {
            VStack(spacing: 7) {
                HStack(spacing: 7) {
                    if !timed { CardTitle("تاسكس النهارده", "checklist").fixedSize() }
                    IconButton(symbol: timed ? "clock.fill" : "clock", label: timed ? "من غير وقت" : "حط وقت للتاسك", frame: 24) {
                        timed.toggle()
                        if timed { from = nextHalfHour(); to = from.addingTimeInterval(1800); focused = true }
                    }
                    .foregroundStyle(timed ? Color.task : .ink2)
                    if timed {
                        DatePicker("من", selection: $from, displayedComponents: .hourAndMinute).labelsHidden().datePickerStyle(.field).fixedSize()
                        Text(verbatim: "–").foregroundStyle(Color.ink2)
                        DatePicker("إلى", selection: $to, displayedComponents: .hourAndMinute).labelsHidden().datePickerStyle(.field).fixedSize()
                    }
                    TextField("تاسك جديدة، واضغط Enter", text: $title)
                        .textFieldStyle(.plain).focused($focused).font(.system(size: 12))
                        .padding(.horizontal, 9).frame(height: 25)
                        .background(Color.raised, in: Capsule())
                        .onSubmit(add)
                    Text(verbatim: "\(mine.filter(\.isDone).count)/\(mine.count)").font(.system(size: 12, weight: .semibold)).foregroundStyle(Color.ink2).monospacedDigit()
                }
                HStack(spacing: 12) {
                    if list.isEmpty {
                        Text("يومك فاضي. اكتب أول تاسك فوق.").font(.system(size: 12)).foregroundStyle(Color.ink2)
                            .frame(maxWidth: .infinity, maxHeight: .infinity)
                    } else {
                        ScrollView(showsIndicators: false) {
                            VStack(spacing: 2) { ForEach(list) { row($0) } }
                        }
                    }
                    Progress(today: r.taskProgress(model.today), week: week.map(r.taskProgress), days: week, color: .task, style: model.prefs.chartStyle)
                }
            }
        }
    }

    private func row(_ t: TaskItem) -> some View {
        let active = t.isActive(on: model.today, minute: model.minuteOfDay)
        return HStack(spacing: 7) {
            Button { model.toggleTask(t) } label: {
                Image(systemName: t.isDone ? "checkmark.circle.fill" : "circle").font(.system(size: 14))
                    .foregroundStyle(t.isDone ? Color.good : .ink).contentShape(Rectangle())
            }
            .buttonStyle(.plain).accessibilityLabel(t.isDone ? "رجّعها" : "خلصت").accessibilityValue(t.title)
            if let range = AppModel.timeRange(t) {
                Text(verbatim: range).font(.system(size: 11, weight: .semibold)).monospacedDigit().foregroundStyle(active ? Color.good : .ink2).fixedSize()
            } else if t.day < model.today {
                Text("متأخرة").font(.system(size: 11, weight: .semibold)).foregroundStyle(Color.bad)
            }
            Text(t.title).font(.system(size: 12.5, weight: .medium)).lineLimit(1).strikethrough(t.isDone).foregroundStyle(t.isDone ? Color.ink2 : .ink)
            Spacer(minLength: 0)
            if hovered == t.id { IconButton(symbol: "xmark", label: "امسح", size: 9, frame: 20) { model.removeTask(t) }.foregroundStyle(Color.ink2) }
        }
        .padding(.horizontal, 6).frame(height: 27)
        .background(active ? Color.good.opacity(0.2) : .clear, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
        .contentShape(Rectangle())
        .onHover { hovered = $0 ? t.id : hovered == t.id ? nil : hovered }
        .contextMenu { Button("امسح", role: .destructive) { model.removeTask(t) } }
        .help(t.title)
    }

    private func add() {
        func minute(_ d: Date) -> Int { let c = DayKey.calendar.dateComponents([.hour, .minute], from: d); return c.hour! * 60 + c.minute! }
        model.addTask(title, start: timed ? minute(from) : nil, end: timed ? minute(to) : nil)
        title = ""
        if timed { let length = to.timeIntervalSince(from); from = to; to = from.addingTimeInterval(length > 0 ? length : 1800) }
        focused = true
    }

    private func nextHalfHour() -> Date {
        Date(timeIntervalSince1970: (model.now.timeIntervalSince1970 / 1800).rounded(.up) * 1800)
    }
}

// MARK: Worship

struct WorshipCard: View {
    let model: AppModel

    var body: some View {
        let r = model.records, day = model.today, week = DayKey.last(7, endingAt: model.now), sky = model.sky
        Card {
            VStack(spacing: 7) {
                HStack(spacing: 6) {
                    Text(verbatim: "\(model.next.name) \(model.timeToNext)").font(.system(size: 12, weight: .bold)).foregroundStyle(sky).fixedSize()
                    Text(verbatim: "الرواتب \(r.sunnahRakaas(day))/12").font(.system(size: 11)).foregroundStyle(Color.ink2).monospacedDigit().fixedSize()
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: 5) { ForEach(r.extras) { chip($0) } }
                    }
                }
                .frame(height: 24)
                HStack(spacing: 12) {
                    HStack(alignment: .top, spacing: 4) {
                        column("الفجر", model.schedule.today[.fajr], Prayer.fajr.recordID, .fajr)
                        column("الضحى", duha, Records.duha, nil)
                        column(model.schedule.today.moments[Prayer.dhuhr.rawValue].name, model.schedule.today[.dhuhr], Prayer.dhuhr.recordID, .dhuhr)
                        column("العصر", model.schedule.today[.asr], Prayer.asr.recordID, .asr)
                        column("المغرب", model.schedule.today[.maghrib], Prayer.maghrib.recordID, .maghrib)
                        column("العشاء", model.schedule.today[.isha], Prayer.isha.recordID, .isha)
                    }
                    Progress(today: r.worshipProgress(day), week: week.map(r.worshipProgress), days: week, color: sky, style: model.prefs.chartStyle)
                }
            }
        }
    }

    /// Duha starts about a quarter of an hour after sunrise.
    private var duha: Date { model.schedule.today[.sunrise].addingTimeInterval(15 * 60) }

    private func chip(_ e: ExtraWorship) -> some View {
        let on = model.records.isDone(e.id, model.today)
        return Button { model.records.toggleWorship(e.id, model.today) } label: {
            HStack(spacing: 4) {
                Image(systemName: on ? "checkmark.circle.fill" : "circle").foregroundStyle(on ? model.sky : .ink2)
                Text(e.name)
            }
            .font(.system(size: 11, weight: .semibold)).padding(.horizontal, 8).frame(height: 23)
            .background(Color.raised, in: Capsule()).contentShape(Capsule())
        }
        .buttonStyle(.plain).accessibilityAddTraits(.isToggle).accessibilityValue(on ? "خلصت" : "لسه")
    }

    private func column(_ name: String, _ time: Date, _ id: String, _ prayer: Prayer?) -> some View {
        let on = model.records.isDone(id, model.today), isNext = prayer != nil && model.next.prayer == prayer && model.next.date == time
        return VStack(spacing: 4) {
            Button { model.records.toggleWorship(id, model.today) } label: {
                VStack(spacing: 3) {
                    Image(systemName: on ? "checkmark.circle.fill" : "circle").font(.system(size: 15, weight: .medium)).foregroundStyle(on ? model.sky : .ink)
                    Text(name).font(.system(size: 11, weight: .semibold)).foregroundStyle(isNext ? model.sky : .ink)
                    Text(verbatim: model.clock(time, suffix: false)).font(.system(size: 11, weight: .medium, design: .rounded)).monospacedDigit().foregroundStyle(Color.ink2)
                }
                .lineLimit(1).minimumScaleFactor(0.8)
                .frame(maxWidth: .infinity).frame(height: 63)
                .background(Color.card, in: RoundedRectangle(cornerRadius: 11, style: .continuous))
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain).accessibilityAddTraits(.isToggle).accessibilityValue(on ? "صليتها" : "لسه")
            HStack(spacing: 2) {
                ForEach(Sunnah.all.filter { $0.prayer == prayer }) { s in
                    let done = model.records.isDone(s.id, model.today)
                    Button { model.records.toggleWorship(s.id, model.today) } label: {
                        Text(verbatim: "+\(s.rakaas)").font(.system(size: 10, weight: .bold)).monospacedDigit()
                            .foregroundStyle(done ? Color.onAccent : .ink2)
                            .frame(maxWidth: 26).frame(height: 18).background(done ? model.sky : .raised, in: Capsule()).contentShape(Capsule())
                    }
                    .buttonStyle(.plain).help(s.name).accessibilityLabel(s.name).accessibilityValue(done ? "خلصت" : "لسه")
                }
            }
            .frame(height: 18)
        }
    }
}

// MARK: Prayer page

struct PrayerPage: View {
    let model: AppModel
    var body: some View {
        GeometryReader { geo in
            HStack(spacing: 8) {
                WorshipCard(model: model).frame(width: geo.size.width * 0.46)
                Card { PrayerView(model: model) }
            }
        }
    }
}

/// The day as the sun's path: Fajr and Isha sit below the horizon, Dhuhr near the top.
struct PrayerView: View {
    let model: AppModel
    @State private var rise = 0.0
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        SunArc(model: model, rise: rise)
            .onAppear { withAnimation(reduceMotion ? nil : .spring(response: 0.8, dampingFraction: 0.78).delay(0.12)) { rise = 1 } }
    }
}

/// `rise` 0 is the flat line under the notch, 1 the sun's full path.
private struct SunArc: View, Animatable {
    let model: AppModel
    var rise: Double
    var animatableData: Double { get { rise } set { rise = newValue } }

    var body: some View {
        let day = model.schedule.today, next = model.next
        VStack(alignment: .leading, spacing: 0) {
            CardTitle(model.city.name, "location.fill")
            GeometryReader { geo in
                let sun = SunPath(day: day, size: CGSize(width: geo.size.width, height: geo.size.height - 34), rise: rise)
                ZStack {
                    Path { p in
                        p.move(to: CGPoint(x: 0, y: sun.horizon))
                        p.addLine(to: CGPoint(x: geo.size.width, y: sun.horizon))
                    }.stroke(Color.track, style: StrokeStyle(lineWidth: 1, dash: [2, 4]))
                    sun.path(to: day[.isha]).stroke(Color.track, lineWidth: 2)
                    sun.path(to: model.now)
                        .stroke(LinearGradient(colors: Prayer.allCases.map(\.sky), startPoint: .trailing, endPoint: .leading),
                                style: StrokeStyle(lineWidth: 2.5, lineCap: .round))
                    ForEach(day.moments, id: \.prayer) { m in
                        let point = sun.point(m.date), isNext = m == next
                        Circle().fill(m.date <= model.now || isNext ? m.prayer.sky : Color.ink2).frame(width: 7, height: 7).position(point)
                        VStack(spacing: 1) {
                            Text(m.name).font(.system(size: 11, weight: isNext ? .bold : .medium))
                            Text(verbatim: model.clock(m.date, suffix: false)).font(.system(size: 11, weight: .medium, design: .rounded)).monospacedDigit()
                        }
                        .foregroundStyle(isNext ? m.prayer.sky : m.prayer == .sunrise ? .ink2 : .ink)
                        .fixedSize().position(x: point.x, y: geo.size.height - 14)
                        .accessibilityElement(children: .combine)
                    }
                    if model.now >= day[.fajr], model.now <= day[.isha] {
                        Circle().fill(Color.ink).frame(width: 13, height: 13).shadow(color: model.sky, radius: 7).position(sun.point(model.now))
                    }
                }
            }
            // Points are computed right to left already.
            .environment(\.layoutDirection, .leftToRight)
        }
    }
}

private struct SunPath {
    let day: PrayerDay
    let size: CGSize
    let rise: Double
    private let inset: CGFloat = 22
    var horizon: CGFloat { size.height * 0.72 }

    func point(_ date: Date) -> CGPoint {
        let f = date.timeIntervalSince(day[.fajr]) / day[.isha].timeIntervalSince(day[.fajr])
        let s = date.timeIntervalSince(day[.sunrise]) / day[.maghrib].timeIntervalSince(day[.sunrise])
        return CGPoint(x: size.width - inset - (size.width - 2 * inset) * f, y: horizon - sin(.pi * s) * (horizon - 8) * rise)
    }

    func path(to end: Date) -> Path {
        Path { p in
            let total = min(end, day[.isha]).timeIntervalSince(day[.fajr])
            guard total > 0 else { return }
            p.move(to: point(day[.fajr]))
            for i in 1...80 { p.addLine(to: point(day[.fajr].addingTimeInterval(total * Double(i) / 80))) }
        }
    }
}

// MARK: Clock

struct ClockFace: View {
    let prefs: Preferences
    var style: ClockStyle?
    let date: Date
    let sky: Color

    private var accent: Color { prefs.clockColor == 0 ? sky : Color(hex: prefs.clockColor) }
    private var design: Font.Design {
        switch prefs.clockFont { case .standard: .default; case .rounded: .rounded; case .serif: .serif; case .mono: .monospaced }
    }
    private func font(_ size: CGFloat, _ weight: Font.Weight = .semibold) -> Font { .system(size: size, weight: weight, design: design) }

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
                        Text(Self.weekday.string(from: date)).font(font(13)); Text(Self.month.string(from: date)).font(.system(size: 11)).foregroundStyle(Color.ink2)
                        Text(verbatim: "\(time) \(half)").font(font(12))
                    }
                }
            case .hijri:
                HStack(spacing: 8) {
                    Text(verbatim: Self.hijriDay.string(from: date)).font(font(46, .bold)).foregroundStyle(accent)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(Self.hijriMonth.string(from: date)).font(font(13)); Text(verbatim: Self.hijriYear.string(from: date) + " هـ").font(.system(size: 11)).foregroundStyle(Color.ink2)
                        Text(verbatim: "\(time) \(half)").font(font(12))
                    }
                }
                fullDate
            case .terminal:
                HStack(spacing: 6) {
                    Text(verbatim: ">").foregroundStyle(accent); Text(verbatim: String(format: "%02d:%02d", h, m))
                }
                .font(.system(size: 24, weight: .semibold, design: .monospaced)).environment(\.layoutDirection, .leftToRight)
                Text(verbatim: DayKey.of(date)).font(.system(size: 11, design: .monospaced)).foregroundStyle(Color.ink2)
            }
            Spacer(minLength: 0)
            if style != .hijri {
                Text(verbatim: Self.hijri.string(from: date) + " هـ").font(.system(size: 11.5, weight: .semibold)).foregroundStyle(accent)
            }
        }
        .monospacedDigit().lineLimit(2).minimumScaleFactor(0.7)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(time) \(half)، \(Self.weekday.string(from: date)) \(Self.dayMonth.string(from: date))")
    }

    private var fullDate: some View {
        Text(verbatim: Self.weekday.string(from: date) + "، " + Self.dayMonth.string(from: date)).font(.system(size: 11)).foregroundStyle(Color.ink2).lineLimit(1)
    }
    private func side(_ half: String) -> some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(Self.weekday.string(from: date)).font(.system(size: 12, weight: .semibold))
            Text(verbatim: Self.dayMonth.string(from: date)).font(.system(size: 10.5)).foregroundStyle(Color.ink2)
            Text(half).font(.system(size: 11, weight: .bold)).foregroundStyle(accent)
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
                        Text("\(n)").font(.system(size: n % 3 == 0 ? 9.5 : 7.5, weight: n % 3 == 0 ? .bold : .regular)).foregroundStyle(n % 3 == 0 ? Color.ink : .ink2)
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
