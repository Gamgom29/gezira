import GeziraCore
import SwiftUI

extension Color {
    init(_ c: RGB) { self.init(.sRGB, red: c.r, green: c.g, blue: c.b) }
}

/// Where the horizon and the sun are in the open island, measured from its top left corner.
struct SceneLayout: Equatable {
    /// The full scene has room for the sun's path. Pages with a lot in them raise the horizon to a band under the notch.
    enum Kind { case full, band }
    var kind: Kind
    var horizon: CGFloat
    /// The sun's centre, `lift` points above the horizon.
    var x: CGFloat
    var lift: CGFloat
    var radius: CGFloat
    var isMoon = false
    /// The day passes right to left; a song and a timer run left to right.
    var passesFromRight = true

    static let margin: CGFloat = 36
    static let arc: CGFloat = 104
}

extension Fast.Phase {
    var symbol: String { switch self { case .fasting: "fork.knife"; case .suhoor: "moon.fill" } }
    var title: String { switch self { case .fasting: "فاضل على الفطار"; case .suhoor: "فاضل على نهاية السحور" } }
}

extension AppModel {
    var axis: DayAxis {
        let timed = (records.tasks + reminders.tasks).filter { $0.day == today }.flatMap { [$0.start, $0.end].compactMap { $0 } }
        return DayAxis(prayers: schedule.today.moments.map { Self.minute($0.date) }, including: timed, width: openSize.width, margin: SceneLayout.margin)
    }

    static func minute(_ date: Date) -> Int {
        let c = DayKey.calendar.dateComponents([.hour, .minute], from: date)
        return c.hour! * 60 + c.minute!
    }

    var skyColors: SkyColors { SkyColors(now: sunTime, schedule: schedule) }

    /// The page is a full scene, or the horizon rises to leave it room.
    private var sceneKind: SceneLayout.Kind {
        switch tab {
        case .home: showsWeek || reading != nil ? .band : .full
        case .prayer, .focus: .full
        case .media: media == .youtube ? .band : .full
        default: .band
        }
    }

    var scene: SceneLayout {
        let kind = sceneKind, day = schedule.today
        let line = notch.height + (kind == .full ? 144 : 30)
        // A song or a timer moves the sun along the line itself.
        if let f = lineProgress {
            let w = openSize.width - 2 * SceneLayout.margin
            return SceneLayout(kind: kind, horizon: line, x: SceneLayout.margin + w * min(1, max(0, f)), lift: 0, radius: 9, passesFromRight: false)
        }
        let x = axis.x(Double(Self.minute(sunTime))), full = kind == .full
        if horizon.isNight {
            return SceneLayout(kind: kind, horizon: line, x: x, lift: full ? 18 + 10 * horizon.altitude : 14, radius: full ? 11 : 6, isMoon: true)
        }
        let up = sunTime.timeIntervalSince(day[.sunrise]) / day[.maghrib].timeIntervalSince(day[.sunrise])
        // Just under the line it still glows; then it is gone.
        let height = (0...1).contains(up) ? sin(.pi * up) : -0.3 * min(1, (up < 0 ? -up : up - 1) * 12)
        return SceneLayout(kind: kind, horizon: line, x: x, lift: height * (full ? SceneLayout.arc : 17), radius: full ? 14 : 7)
    }

    /// 0...1 along the line from its left end, when something other than the day moves the sun.
    var lineProgress: Double? {
        if let scrub { return scrub }
        if tab == .media, media == .music, let t = music.track, t.duration > 0 { return t.position(at: now) / t.duration }
        // Live radio is always at the end of the line.
        if tab == .media, media == .radio { return radio.isOn ? 1 : 0 }
        if tab == .focus { return focusLine }
        return nil
    }

    private var focusLine: Double {
        switch focusMode {
        case .pomodoro: pomodoro.countdown.remaining(at: now) / 3600
        case .timer: countdown.remaining(at: now) / 3600
        case .stopwatch: stopwatch.elapsed(at: now).truncatingRemainder(dividingBy: 3600) / 3600
        }
    }
}

/// The backdrop of the open island: the real sky, the horizon and the ground under it.
struct SkyScene: View {
    let model: AppModel
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        let s = model.scene, moment = model.skyColors, look = model.prefs.look, size = model.openSize
        ZStack(alignment: .topLeading) {
            if look != .sky { LookBackground(look: look) }
            Landscape(horizon: s.horizon, x: s.x, lift: s.lift, radius: s.radius, strip: model.notch.height, colors: moment, look: look,
                      layout: s, marks: marks(s), fast: fast(s), isCalling: model.isCalling, arc: s.kind == .full && model.lineProgress == nil && !s.isMoon ? arc : nil)
                // Dragging and playback follow directly; a change of page moves the horizon.
                .animation(reduceMotion || model.scrub != nil ? nil : .spring(response: 0.5, dampingFraction: 0.88), value: model.page)
        }
        .frame(width: size.width, height: size.height, alignment: .topLeading)
        .environment(\.layoutDirection, .leftToRight)
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }

    /// Prayer times on the line, when the line is the day.
    private func marks(_ s: SceneLayout) -> [Landscape.Mark] {
        guard s.kind == .full, model.tab == .home || model.tab == .prayer else { return [] }
        let axis = model.axis
        return model.schedule.today.moments.map { .init(x: axis.x(Double(AppModel.minute($0.date))), isPast: $0.date <= model.now, isNext: $0 == model.next, color: $0.prayer.sky) }
    }

    /// The fasting hours of a day of Ramadan on the line.
    private func fast(_ s: SceneLayout) -> ClosedRange<CGFloat>? {
        guard model.ramadanDay != nil, s.kind == .full, model.tab == .home || model.tab == .prayer else { return nil }
        let day = model.schedule.today, axis = model.axis
        return axis.x(Double(AppModel.minute(day[.maghrib])))...axis.x(Double(AppModel.minute(day[.fajr])))
    }

    private var arc: ClosedRange<CGFloat> {
        let day = model.schedule.today, axis = model.axis
        let a = axis.x(Double(AppModel.minute(day[.maghrib]))), b = axis.x(Double(AppModel.minute(day[.sunrise])))
        return min(a, b)...max(a, b)
    }
}

private struct Landscape: View, Animatable {
    struct Mark: Equatable { let x: CGFloat; let isPast, isNext: Bool; let color: Color }

    var horizon: CGFloat, x: CGFloat, lift: CGFloat, radius: CGFloat
    let strip: CGFloat
    let colors: SkyColors
    let look: Look
    let layout: SceneLayout
    let marks: [Mark]
    let fast: ClosedRange<CGFloat>?
    let isCalling: Bool
    let arc: ClosedRange<CGFloat>?

    var animatableData: AnimatablePair<AnimatablePair<CGFloat, CGFloat>, AnimatablePair<CGFloat, CGFloat>> {
        get { .init(.init(horizon, x), .init(lift, radius)) }
        set { horizon = newValue.first.first; x = newValue.first.second; lift = newValue.second.first; radius = newValue.second.second }
    }

    var body: some View {
        GeometryReader { geo in
            let w = geo.size.width, sun = Color(colors.sun), center = CGPoint(x: x, y: horizon - lift)
            // A song's sun sits on the line; the real one goes behind it.
            let onLine = !layout.passesFromRight
            ZStack(alignment: .topLeading) {
                ZStack(alignment: .top) {
                    if look == .sky {
                        LinearGradient(stops: [.init(color: .black, location: 0), .init(color: Color(colors.top), location: 0.26),
                                               .init(color: Color(colors.middle), location: 0.66), .init(color: Color(colors.low), location: 1)], startPoint: .top, endPoint: .bottom)
                            .padding(.top, strip)
                    }
                    if look != .white { Stars().opacity(colors.stars * 0.9) }
                    RadialGradient(colors: [sun.opacity(look == .white ? 0.6 : 0.5), sun.opacity(0.14), sun.opacity(0)], center: .center, startRadius: 0, endRadius: glow)
                        .frame(width: glow * 2, height: glow * 2).position(center)
                    // The strip with the words stays as dark as the camera housing.
                    if look == .sky || look == .black {
                        LinearGradient(stops: [.init(color: .black, location: 0.55), .init(color: .clear, location: 1)], startPoint: .top, endPoint: .bottom).frame(height: strip * 1.5)
                    }
                }
                .frame(width: w, height: horizon).clipped()

                Group {
                    if look == .sky { Color(colors.ground) } else { Color.card }
                }
                .frame(width: w, height: max(0, geo.size.height - horizon)).offset(y: horizon)

                if let arc {
                    SunArc(range: arc, horizon: horizon).stroke(Color.ink.opacity(0.3), style: StrokeStyle(lineWidth: 1.5, lineCap: .round, dash: [0.5, 6])).transition(.opacity)
                }

                if !onLine {
                    // As one picture: else the disc vanishes when its shadow reaches the line while the island stays open.
                    ZStack { disc(sun, center, shadow: radius * 0.8) }.frame(width: w, height: horizon).compositingGroup().clipped()
                }

                if isCalling { CallGlow(color: Color(colors.low), y: horizon) .transition(.opacity) }
                Rectangle().fill(Color.ink.opacity(0.3)).frame(width: w, height: 1.5).offset(y: horizon - 0.75)
                Rectangle().fill(sun).frame(width: max(0, layout.passesFromRight ? w - x : x), height: 2.5).offset(x: layout.passesFromRight ? x : 0, y: horizon - 1.25)
                if let fast {
                    Capsule().fill(LinearGradient(colors: [Prayer.maghrib.sky, Prayer.asr.sky, Prayer.fajr.sky], startPoint: .leading, endPoint: .trailing))
                        .opacity(0.55).frame(width: fast.upperBound - fast.lowerBound, height: 6).offset(x: fast.lowerBound, y: horizon - 3)
                }
                ForEach(marks.indices, id: \.self) { i in
                    let m = marks[i], side: CGFloat = m.isNext ? 10 : 7
                    Circle().fill(m.isPast || m.isNext ? m.color : Color(white: 0.72)).frame(width: side, height: side).position(x: m.x, y: horizon)
                }
                if let fast {
                    badge(Fast.Phase.fasting.symbol, Prayer.maghrib.sky).position(x: fast.lowerBound, y: horizon)
                    badge(Fast.Phase.suhoor.symbol, Prayer.fajr.sky).position(x: fast.upperBound, y: horizon)
                }
                if onLine { disc(sun, center, shadow: 6) }
                else { Capsule().fill(sun).frame(width: 3, height: 11).position(x: x, y: horizon) }
            }
        }
        // The sun keeps its real colour on the white island too.
        .animation(.easeInOut(duration: 1), value: isCalling)
    }

    private func badge(_ symbol: String, _ color: Color) -> some View {
        Image(systemName: symbol).font(.ui(size: 9.5, weight: .bold)).foregroundStyle(Color.onAccent).frame(width: 19, height: 19).background(color, in: Circle())
    }

    private var glow: CGFloat { layout.kind == .full ? 110 : 70 }

    private func disc(_ color: Color, _ center: CGPoint, shadow: CGFloat) -> some View {
        SunOrMoon(isMoon: layout.isMoon).fill(color).frame(width: radius * 2, height: radius * 2).shadow(color: color.opacity(0.85), radius: shadow).position(center)
    }
}

private struct SunOrMoon: Shape {
    let isMoon: Bool
    func path(in r: CGRect) -> Path {
        let disc = Path(ellipseIn: r)
        guard isMoon else { return disc }
        return disc.subtracting(Path(ellipseIn: CGRect(x: r.minX - r.width * 0.22, y: r.minY - r.height * 0.08, width: r.width * 0.86, height: r.height * 0.86)))
    }
}

/// The path the sun takes above the line, from sunrise to Maghrib.
private struct SunArc: Shape {
    let range: ClosedRange<CGFloat>
    let horizon: CGFloat
    func path(in r: CGRect) -> Path {
        Path { p in
            for i in 0...60 {
                let f = CGFloat(i) / 60, point = CGPoint(x: range.lowerBound + (range.upperBound - range.lowerBound) * f, y: horizon - sin(.pi * f) * SceneLayout.arc)
                if i == 0 { p.move(to: point) } else { p.addLine(to: point) }
            }
        }
    }
}

private struct Stars: View {
    var body: some View {
        Canvas { c, size in
            // The same stars every night.
            var seed: UInt64 = 7
            func next() -> CGFloat { seed = seed &* 6364136223846793005 &+ 1442695040888963407; return CGFloat(seed >> 33) / CGFloat(UInt32.max >> 1) }
            for _ in 0..<70 {
                let p = CGPoint(x: next() * size.width, y: 34 + next() * 120), r = 0.5 + next() * 0.7, a = 0.35 + next() * 0.6
                if p.y < size.height - 6 { c.fill(Path(ellipseIn: CGRect(x: p.x - r, y: p.y - r, width: r * 2, height: r * 2)), with: .color(.white.opacity(a))) }
            }
        }
    }
}

/// The horizon breathes for a minute at the call to prayer.
private struct CallGlow: View {
    let color: Color
    let y: CGFloat
    @State private var bright = false
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    var body: some View {
        GeometryReader { g in
            Rectangle().fill(color).frame(width: g.size.width, height: 16).blur(radius: 12).offset(y: y - 8)
            Rectangle().fill(color).brightness(0.15).frame(width: g.size.width, height: 5).blur(radius: 2).offset(y: y - 2.5)
        }
        .opacity(bright || reduceMotion ? 1 : 0.3)
        .onAppear { if !reduceMotion { withAnimation(.easeInOut(duration: 1.6).repeatForever(autoreverses: true)) { bright = true } } }
    }
}

/// Drags the sun along the line. The line itself is drawn by the scene.
struct LineScrubber: View {
    let model: AppModel
    let value: Double
    var steps: Double?
    let label: String
    /// `live` sets the value while dragging.
    var live = false
    let set: (Double) -> Void

    var body: some View {
        GeometryReader { g in
            let w = g.size.width - 2 * SceneLayout.margin
            Color.clear.contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0)
                    .onChanged { v in
                        let f = min(1, max(0, (v.location.x - SceneLayout.margin) / w)), snapped = steps.map { (f * $0).rounded() / $0 } ?? f
                        if live { set(snapped) } else { model.scrub = snapped }
                    }
                    .onEnded { _ in if let f = model.scrub { set(f); model.scrub = nil } })
        }
        .frame(height: 34)
        .environment(\.layoutDirection, .leftToRight)
        .accessibilityElement(children: .ignore).accessibilityLabel(label).accessibilityValue("\(Int(value * 100))%")
        .accessibilityAdjustableAction { let step = steps.map { 1 / $0 } ?? 0.05; set(min(1, max(0, value + ($0 == .increment ? step : -step)))) }
    }
}

// MARK: Navigation

/// The pages as words on both sides of the camera housing.
struct NavStrip: View {
    let model: AppModel

    static let slot: CGFloat = 66
    static let right: [Tab] = [.home, .prayer, .calendar, .media, .focus]
    static let left: [Tab] = [.files, .camera, .games, .tools]
    private static let edge: CGFloat = 20, gap: CGFloat = 14

    /// The middle of a word, from the middle of the island. Positive is to the right.
    static func center(of tab: Tab, in model: AppModel) -> CGFloat? {
        if let i = right.firstIndex(of: tab) { return model.openSize.width / 2 - edge - slot * (CGFloat(i) + 0.5) }
        if let i = left.firstIndex(of: tab) { return -(model.notch.width / 2 + gap + slot * (CGFloat(i) + 0.5)) }
        return nil
    }

    var body: some View {
        let side = (model.openSize.width - model.notch.width) / 2
        HStack(spacing: 0) {
            HStack(spacing: 0) {
                ForEach(Self.right, id: \.self) { NavWord(model: model, tab: $0) }
                Spacer(minLength: 0)
            }
            .padding(.leading, Self.edge).frame(width: side)
            Color.clear.frame(width: model.notch.width)
            HStack(spacing: 0) {
                ForEach(Self.left, id: \.self) { NavWord(model: model, tab: $0) }
                Spacer(minLength: 0)
                battery.padding(.trailing, 6)
                IconButton(symbol: model.isPinned ? "pin.fill" : "pin", label: model.isPinned ? "فك التثبيت" : "ثبّته مفتوح", size: 12, frame: 26) { model.isPinned.toggle() }
                    .foregroundStyle(model.isPinned ? model.sky : .ink2)
                IconButton(symbol: "gearshape.fill", label: "الإعدادات", size: 12, frame: 26) { model.openSettings(.general) }
            }
            .foregroundStyle(Color.ink2)
            .padding(.leading, Self.gap).padding(.trailing, 14).frame(width: side)
        }
        .frame(height: model.notch.height)
    }

    @ViewBuilder private var battery: some View {
        if let p = model.battery.percent {
            HStack(spacing: 4) {
                Image(systemName: model.battery.isPluggedIn ? "battery.100percent.bolt" : p > 60 ? "battery.75percent" : p > 20 ? "battery.50percent" : "battery.25percent")
                Text(verbatim: "\(p)%").monospacedDigit()
            }
            .font(.ui(size: 11.5, weight: .semibold)).fixedSize()
            .foregroundStyle(model.battery.isPluggedIn ? Color.good : p <= 20 ? .bad : .ink2)
            .accessibilityElement(children: .combine)
        }
    }
}

private struct NavWord: View {
    let model: AppModel
    let tab: Tab
    @State private var hovering = false

    var body: some View {
        let selected = model.tab.word == tab
        Button {
            // From the week or a reading, the word leads back to today.
            if tab == .home { model.showsWeek = false; model.reading = nil }
            model.tab = tab
        } label: {
            HStack(spacing: 4) {
                Text(tab.title)
                if tab == .files, !model.files.isEmpty { Text(verbatim: "\(model.files.count)").font(.ui(size: 10.5, weight: .bold)).monospacedDigit().foregroundStyle(selected ? Color.onAccent : model.sky) }
            }
            .font(.ui(size: 13, weight: selected ? .bold : .medium)).fixedSize()
            .foregroundStyle(selected ? Color.onAccent : hovering ? .ink : .ink2)
            .frame(width: NavStrip.slot - 4, height: 23)
            .background(selected ? model.sky : .clear, in: Capsule())
            .frame(width: NavStrip.slot, height: model.notch.height).contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .accessibilityAddTraits(selected ? .isSelected : [])
    }
}
