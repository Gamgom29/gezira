import AppKit
import GeziraCore
import SwiftUI
import UniformTypeIdentifiers

// MARK: Focus

struct FocusView: View {
    let model: AppModel

    var body: some View {
        let mode = model.focusMode
        Card(padding: 14) {
            VStack(spacing: 10) {
                HStack(spacing: 10) {
                    Segments(items: FocusMode.allCases, selection: Bindable(model).focusMode, title: \.title)
                    if mode == .pomodoro { phase }
                    Spacer()
                    controls
                }
                if mode != .pomodoro { Spacer(minLength: 0) }
                HStack(spacing: 18) {
                    Text(verbatim: timeText).font(.system(size: 42, weight: .semibold, design: .rounded)).monospacedDigit()
                        .foregroundStyle(isRunning ? model.sky : .ink).frame(minWidth: 128, alignment: .leading).fixedSize()
                    if mode == .stopwatch {
                        Text("بيعد لحد ما توقّفه").font(.system(size: 12)).foregroundStyle(Color.ink2); Spacer()
                    } else {
                        Ruler(minutes: rulerMinutes, color: model.sky, isLocked: isActive, set: setMinutes)
                    }
                }
                Spacer(minLength: 0)
                if mode == .pomodoro { settings }
            }
        }
    }

    private var phase: some View {
        let p = model.pomodoro
        return HStack(spacing: 5) {
            Text(p.phase == .work ? "تركيز" : p.phase == .shortBreak ? "استراحة قصيرة" : "استراحة طويلة").font(.system(size: 12, weight: .semibold)).foregroundStyle(model.sky)
            ForEach(0..<model.prefs.focus.total, id: \.self) { Circle().fill($0 < p.completed ? model.sky : .track).frame(width: 6, height: 6) }
        }
        .accessibilityElement(children: .combine)
    }

    private var isActive: Bool {
        switch model.focusMode { case .pomodoro: model.pomodoro.countdown.isActive || model.pomodoro.phase != .work; case .timer: model.countdown.isActive; case .stopwatch: model.stopwatch.isActive }
    }
    private var isRunning: Bool {
        switch model.focusMode { case .pomodoro: model.pomodoro.countdown.isRunning; case .timer: model.countdown.isRunning; case .stopwatch: model.stopwatch.isRunning }
    }
    private var timeText: String {
        switch model.focusMode {
        case .pomodoro: Countdown.format(model.pomodoro.countdown.remaining(at: model.now))
        case .timer: Countdown.format(model.countdown.remaining(at: model.now))
        case .stopwatch: Countdown.format(model.stopwatch.elapsed(at: model.now).rounded(.down))
        }
    }
    private var rulerMinutes: Double {
        (model.focusMode == .pomodoro ? model.pomodoro.countdown : model.countdown).remaining(at: model.now) / 60
    }
    private func setMinutes(_ m: Int) {
        if model.focusMode == .pomodoro { model.prefs.focus.work = m } else { model.countdown.setDuration(Double(m * 60)) }
    }

    private var controls: some View {
        HStack(spacing: 8) {
            if isActive {
                IconButton(symbol: "arrow.counterclockwise", label: "من الأول") {
                    switch model.focusMode { case .pomodoro: model.pomodoro.reset(model.prefs.focus); case .timer: model.countdown.stop(); case .stopwatch: model.stopwatch.reset() }
                }
            }
            if model.focusMode == .pomodoro { IconButton(symbol: "forward.end.fill", label: "اللي بعدها") { model.pomodoro.skip(model.prefs.focus, at: Date()) } }
            Button(isRunning ? "وقّف" : isActive ? "كمّل" : "ابدأ") {
                switch model.focusMode { case .pomodoro: model.togglePomodoro(); case .timer: model.toggleTimer(); case .stopwatch: model.toggleStopwatch() }
            }
            .buttonStyle(IslandButtonStyle(fill: model.sky, foreground: .onAccent, padding: 18)).font(.system(size: 13, weight: .bold))
        }
    }

    private var settings: some View {
        let today = model.records.focusLog[model.today] ?? FocusDay(), goal = model.prefs.focus.dailyGoal
        let f = Bindable(model).prefs.focus
        return HStack(spacing: 18) {
            Stepper2(title: "استراحة قصيرة", value: f.shortBreak, range: 1...30, step: 1, unit: "د", color: model.sky)
            Stepper2(title: "استراحة طويلة", value: f.longBreak, range: 5...60, step: 5, unit: "د", color: model.sky)
            Stepper2(title: "جلسات قبل الطويلة", value: f.beforeLong, range: 1...8, step: 1, unit: "", color: model.sky)
            Stepper2(title: "إجمالي الجلسات", value: f.total, range: 1...12, step: 1, unit: "", color: model.sky)
            Stepper2(title: "هدف اليوم", value: f.dailyGoal, range: 15...600, step: 15, unit: "د", color: model.sky)
            Spacer()
            VStack(alignment: .leading, spacing: 4) {
                Text(verbatim: "النهارده \(today.minutes) د · \(today.sessions) جلسة").font(.system(size: 11.5, weight: .semibold)).monospacedDigit()
                ZStack(alignment: .leading) {
                    Capsule().fill(Color.track)
                    Capsule().fill(model.sky).frame(width: 130 * min(1, Double(today.minutes) / Double(goal)))
                }
                .frame(width: 130, height: 5)
            }
        }
    }
}

struct Stepper2: View {
    let title: String
    @Binding var value: Int
    let range: ClosedRange<Int>
    let step: Int
    let unit: String
    let color: Color
    var body: some View {
        VStack(spacing: 2) {
            Text(title).font(.system(size: 10.5)).foregroundStyle(Color.ink2).fixedSize()
            HStack(spacing: 4) {
                IconButton(symbol: "minus", label: "قلّل \(title)", size: 9, frame: 20) { value = max(range.lowerBound, value - step) }
                Text(verbatim: unit.isEmpty ? "\(value)" : "\(value) \(unit)").font(.system(size: 13, weight: .bold, design: .rounded)).monospacedDigit().foregroundStyle(color).frame(minWidth: 36)
                IconButton(symbol: "plus", label: "زوّد \(title)", size: 9, frame: 20) { value = min(range.upperBound, value + step) }
            }
        }
    }
}

/// Minutes from 0 to 60. Drag to choose; while running it empties.
private struct Ruler: View {
    let minutes: Double
    let color: Color
    let isLocked: Bool
    let set: (Int) -> Void

    var body: some View {
        GeometryReader { g in
            let w = g.size.width - 16
            ZStack(alignment: .topLeading) {
                ForEach(0..<61) { m in
                    let x = 8 + w * CGFloat(m) / 60, on = Double(m) <= minutes, major = m % 5 == 0
                    Capsule().fill(on ? color : .track).frame(width: major ? 3 : 2, height: major ? 24 : 15).position(x: x, y: 27)
                    if m % 10 == 0 || (major && g.size.width > 420) {
                        Text("\(m)").font(.system(size: 10, weight: .semibold)).monospacedDigit().foregroundStyle(on ? color : .ink2).position(x: x, y: 6)
                    }
                }
                Image(systemName: "arrowtriangle.up.fill").font(.system(size: 9)).foregroundStyle(color).position(x: 8 + w * min(60, minutes) / 60, y: 47)
            }
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0).onChanged { v in
                if !isLocked { set(min(60, max(1, Int((60 * (v.location.x - 8) / w).rounded())))) }
            })
        }
        .frame(height: 52)
        .environment(\.layoutDirection, .leftToRight)
        .accessibilityElement(children: .ignore).accessibilityLabel("المدة").accessibilityValue("\(Int(minutes)) دقيقة")
        .accessibilityAdjustableAction { if !isLocked { set(min(60, max(1, Int(minutes) + ($0 == .increment ? 1 : -1)))) } }
    }
}

// MARK: Files

struct FilesView: View {
    let model: AppModel
    @State private var airTargeted = false

    var body: some View {
        HStack(spacing: 8) {
            Button { model.airDrop(model.files) } label: {
                VStack(spacing: 5) {
                    Image(systemName: "dot.radiowaves.left.and.right").font(.system(size: 22, weight: .semibold))
                    Text("AirDrop").font(.system(size: 14, weight: .bold))
                    Text("اسحب ملف هنا أو اضغط لبعت الكل").font(.system(size: 11)).foregroundStyle(Color.ink2).multilineTextAlignment(.center)
                }
                .foregroundStyle(Color(dark: 0x6FA8FF, light: 0x1B5FC4))
                .padding(8).frame(width: 148).frame(maxHeight: .infinity)
                .background(Color(hex: 0x3E8BFF).opacity(airTargeted ? 0.4 : 0.16), in: RoundedRectangle(cornerRadius: 18, style: .continuous)).contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .onDrop(of: [.fileURL], isTargeted: $airTargeted) { FileDrop.load($0) { model.airDrop($0) } }

            Card(padding: 8) {
                if model.files.isEmpty {
                    Label(model.isDropTargeted ? "سيبها هنا" : "اسحب ملفاتك هنا وخدها وقت ما تحتاجها", systemImage: "tray.and.arrow.down.fill")
                        .font(.system(size: 13, weight: .medium)).foregroundStyle(model.isDropTargeted ? model.sky : .ink2)
                        .frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    VStack(alignment: .leading, spacing: 4) {
                        ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 4) { ForEach(model.files, id: \.self) { FileTile(url: $0) { model.remove($0) } } } }
                        Spacer(minLength: 0)
                        Button("فضّي الكل", action: model.clearFiles).buttonStyle(IslandButtonStyle()).font(.system(size: 11.5, weight: .semibold))
                    }
                }
            }
            .overlay { if model.isDropTargeted { RoundedRectangle(cornerRadius: 18, style: .continuous).strokeBorder(model.sky, style: StrokeStyle(lineWidth: 1.5, dash: [5, 4])) } }
        }
    }
}

private struct FileTile: View {
    let url: URL
    let remove: (URL) -> Void
    @State private var hovering = false

    var body: some View {
        VStack(spacing: 4) {
            Image(nsImage: NSWorkspace.shared.icon(forFile: url.path)).resizable().frame(width: 42, height: 42)
            Text(url.lastPathComponent).font(.system(size: 11)).lineLimit(1).truncationMode(.middle)
        }
        .frame(width: 88, height: 70)
        .background(hovering ? Color.raised : .clear, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
        .overlay(alignment: .topLeading) {
            if hovering {
                Button { remove(url) } label: { Image(systemName: "xmark.circle.fill").font(.system(size: 14)) }
                    .buttonStyle(.plain).padding(3).help("شيل من القائمة").accessibilityLabel("شيل من القائمة")
            }
        }
        .contentShape(Rectangle())
        .onHover { hovering = $0 }
        .onTapGesture(count: 2) { NSWorkspace.shared.open(url) }
        .onDrag { NSItemProvider(object: url as NSURL) }
        .help(url.lastPathComponent)
    }
}

// MARK: Clipboard

struct ClipboardView: View {
    let model: AppModel
    @State private var copied: UUID?

    var body: some View {
        let items = model.clipboard.items
        if !model.prefs.keepsClipboard {
            VStack(spacing: 8) {
                Text("حفظ اللي بتنسخه مقفول").font(.system(size: 13)).foregroundStyle(Color.ink2)
                Button("شغّله") { model.prefs.keepsClipboard = true }.buttonStyle(IslandButtonStyle()).font(.system(size: 12, weight: .semibold))
            }
        } else if items.isEmpty {
            Text("انسخ أي نص وهتلاقيه هنا. كلمات السر مش بتتسجل.").font(.system(size: 13)).foregroundStyle(Color.ink2)
        } else {
            VStack(alignment: .leading, spacing: 8) {
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 8) { ForEach(items) { card($0) } }
                }
                HStack {
                    Button("امسح الكل", action: model.clipboard.clear).buttonStyle(IslandButtonStyle())
                    Spacer()
                    Text("اضغط على أي حاجة تنسخها تاني").foregroundStyle(Color.ink2)
                }
                .font(.system(size: 11.5, weight: .semibold))
            }
        }
    }

    private func card(_ item: ClipboardService.Item) -> some View {
        Button {
            model.clipboard.copy(item)
            copied = item.id
        } label: {
            VStack(alignment: .leading, spacing: 4) {
                if let c = swatch(item.text) { RoundedRectangle(cornerRadius: 5).fill(c).frame(width: 30, height: 18) }
                Text(verbatim: String(item.text.prefix(300))).font(.system(size: 12, weight: .medium)).lineLimit(4).multilineTextAlignment(.leading)
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading).padding(10).frame(width: 214)
            .background(Color.card, in: RoundedRectangle(cornerRadius: 13, style: .continuous)).contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .overlay(alignment: .bottomTrailing) { IconButton(symbol: "xmark", label: "امسح", size: 9, frame: 22) { model.clipboard.remove(item) }.foregroundStyle(Color.ink2).padding(4) }
    }

    private func swatch(_ t: String) -> Color? {
        guard t.range(of: "^#[0-9A-Fa-f]{6}$", options: .regularExpression) != nil, let v = UInt32(t.dropFirst(), radix: 16) else { return nil }
        return Color(hex: v)
    }
}

// MARK: Monitor

struct MonitorView: View {
    let monitor: MonitorService

    var body: some View {
        let s = monitor.last, all = monitor.samples
        let peak = max(100_000, all.map { max($0.down, $0.up) }.max() ?? 0)
        HStack(spacing: 8) {
            metric("المعالج", "cpu", percent(s.cpu), nil, all.map(\.cpu), Color(dark: 0xFFB04D, light: 0x9A5700))
            metric("الجرافيك", "square.3.layers.3d", percent(s.gpu), nil, all.map(\.gpu), Color(dark: 0xFF7D92, light: 0xC2304F))
            metric("الرامات", "memorychip", gigabytes(monitor.memoryUsed), "من \(gigabytes(monitor.memoryTotal))", all.map(\.memory), Color(dark: 0x6FA8FF, light: 0x1B5FC4))
            metric("النت", "network", "↓ " + rate(s.down), "↑ " + rate(s.up), all.map { $0.down / peak }, .good)
            Card {
                VStack(alignment: .leading, spacing: 6) {
                    CardTitle("الجهاز", "laptopcomputer")
                    Text(verbatim: "فاضي \(gigabytes(UInt64(max(0, monitor.diskFree)))) من \(gigabytes(UInt64(monitor.diskTotal)))").font(.system(size: 12, weight: .semibold))
                    GeometryReader { g in
                        ZStack(alignment: .leading) {
                            Capsule().fill(Color.track)
                            Capsule().fill(Color.ink2).frame(width: g.size.width * (1 - Double(monitor.diskFree) / Double(monitor.diskTotal)))
                        }
                    }
                    .frame(height: 5)
                    if let h = monitor.batteryHealth, let c = monitor.batteryCycles {
                        Text(verbatim: "صحة البطارية \u{2066}\(h)%\u{2069} · \(c) شحنة").font(.system(size: 11.5, weight: .medium))
                    }
                    Text("الحرارة: \(thermal)").font(.system(size: 11.5)).foregroundStyle(Color.ink2)
                }
                .monospacedDigit().lineLimit(1).minimumScaleFactor(0.8)
            }
        }
    }

    private func metric(_ name: String, _ symbol: String, _ value: String, _ note: String?, _ history: [Double], _ color: Color) -> some View {
        Card {
            VStack(alignment: .leading, spacing: 3) {
                CardTitle(name, symbol)
                Text(verbatim: value).font(.system(size: 20, weight: .bold, design: .rounded)).foregroundStyle(color)
                Text(verbatim: note ?? " ").font(.system(size: 11)).foregroundStyle(Color.ink2)
                Spacer(minLength: 0)
                ZStack {
                    TrendLine(values: history, closed: true).fill(LinearGradient(colors: [color.opacity(0.4), .clear], startPoint: .top, endPoint: .bottom))
                    TrendLine(values: history).stroke(color, lineWidth: 1.5)
                }
                .frame(height: 52).environment(\.layoutDirection, .leftToRight).accessibilityHidden(true)
            }
            .monospacedDigit().lineLimit(1).minimumScaleFactor(0.7)
        }
        .accessibilityElement(children: .combine)
    }

    private func percent(_ v: Double) -> String { "\(Int((v * 100).rounded()))%" }
    private func gigabytes(_ b: UInt64) -> String { String(format: "%.1f ج.ب", Double(b) / 1e9) }
    private func rate(_ v: Double) -> String { v >= 1e6 ? String(format: "%.1f م.ب/ث", v / 1e6) : v >= 1000 ? String(format: "%.0f ك.ب/ث", v / 1000) : "0 ك.ب/ث" }
    private var thermal: String {
        switch monitor.thermal { case .nominal: "تمام"; case .fair: "دافي شوية"; case .serious: "سخن"; case .critical: "سخن جدًا"; @unknown default: "مش معروفة" }
    }
}

// MARK: Tools

struct ToolsView: View {
    let model: AppModel
    var body: some View {
        HStack(spacing: 8) {
            Card {
                VStack(alignment: .leading, spacing: 5) {
                    CardTitle("اختصارات سريعة", "bolt.fill")
                    LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 4), count: 5), spacing: 5) {
                        ForEach(QuickAction.all(model)) { a in
                            Button(action: a.run) {
                                VStack(spacing: 3) {
                                    Image(systemName: a.symbol).font(.system(size: 13, weight: .semibold))
                                        .foregroundStyle(a.isOn ? Color.onAccent : .ink).frame(width: 32, height: 32).background(a.isOn ? model.sky : .raised, in: Circle())
                                    Text(a.name).font(.system(size: 10, weight: .medium)).lineLimit(1).minimumScaleFactor(0.8)
                                }
                                .frame(maxWidth: .infinity).contentShape(Rectangle())
                            }
                            .buttonStyle(.plain).accessibilityAddTraits(a.isOn ? .isSelected : [])
                        }
                    }
                }
            }
            .frame(width: 400)
            awake
            tasbeeh
            Card { RadioMini(model: model, radio: model.radio) }
        }
    }

    private var awake: some View {
        let k = model.keepAwake
        return Card {
            VStack(spacing: 6) {
                CardTitle("منع النوم", "cup.and.saucer.fill").frame(maxWidth: .infinity, alignment: .leading)
                Button { k.isOn ? k.stop() : k.start(minutes: nil) } label: {
                    Image(systemName: k.isOn ? "eye.fill" : "moon.zzz.fill").font(.system(size: 18, weight: .semibold)).foregroundStyle(k.isOn ? Color.onAccent : .ink)
                        .frame(width: 44, height: 44).background(k.isOn ? model.sky : .raised, in: Circle()).contentShape(Circle())
                }
                .buttonStyle(.plain).accessibilityLabel(k.isOn ? "سيب الماك ينام" : "امنع النوم")
                Text(verbatim: k.until.map { "صاحي لحد \(AppModel.clock(minutes: minute($0)))" } ?? (k.isOn ? "صاحي على طول" : "الماك هينام عادي")).font(.system(size: 11)).foregroundStyle(Color.ink2)
                HStack(spacing: 4) {
                    ForEach([30, 60, 120], id: \.self) { m in Button(ArabicText.duration(minutes: m)) { k.start(minutes: m) }.buttonStyle(IslandButtonStyle(padding: 9)) }
                }
                .font(.system(size: 11.5, weight: .semibold))
            }
        }
    }

    private func minute(_ d: Date) -> Int { let c = DayKey.calendar.dateComponents([.hour, .minute], from: d); return c.hour! * 60 + c.minute! }

    private var tasbeeh: some View {
        Card {
            VStack(spacing: 4) {
                HStack {
                    CardTitle("السبحة", "circle.hexagongrid.fill")
                    Spacer()
                    if !model.adhkar.isEmpty { Text(verbatim: "\(model.tasbeehIndex % model.adhkar.count + 1)/\(model.adhkar.count)").font(.system(size: 11.5)).foregroundStyle(Color.ink2) }
                }
                if let d = model.dhikr {
                    Button(action: model.tasbeeh) {
                        ZStack {
                            ProgressRing(value: Double(model.tasbeehCount) / Double(max(1, d.count)), color: model.sky, width: 4)
                            Text(verbatim: "\(model.tasbeehCount)").font(.system(size: 19, weight: .bold, design: .rounded)).monospacedDigit()
                        }
                        .frame(width: 60, height: 60).contentShape(Circle())
                    }
                    .buttonStyle(.plain).accessibilityLabel(d.text).accessibilityValue("\(model.tasbeehCount) من \(d.count)")
                    Text(d.text).font(.system(size: 12, weight: .bold)).lineLimit(1).minimumScaleFactor(0.7)
                    HStack(spacing: 4) {
                        Button("اللي بعده", action: model.nextDhikr).buttonStyle(IslandButtonStyle(padding: 9))
                        Button("من الأول", action: model.restartTasbeeh).buttonStyle(IslandButtonStyle(padding: 9))
                    }
                    .font(.system(size: 11, weight: .semibold))
                } else {
                    Button("اختار أذكارك") { model.openSettings(.worship) }.buttonStyle(IslandButtonStyle()).font(.system(size: 12, weight: .semibold)).frame(maxHeight: .infinity)
                }
            }
        }
    }
}
