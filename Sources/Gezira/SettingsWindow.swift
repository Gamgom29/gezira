import AppKit
import Charts
import GeziraCore
import SwiftUI

enum SettingsPage: CaseIterable, Identifiable {
    case general, connections, clock, worship, habits, history, companion, youtube
    var id: Self { self }
    var title: String {
        switch self {
        case .general: "عام"; case .connections: "الربط"; case .clock: "الساعة"; case .worship: "العبادات"; case .habits: "العادات"
        case .history: "السجل"; case .companion: "الرفيق"; case .youtube: "يوتيوب"
        }
    }
    var symbol: String {
        switch self {
        case .general: "gearshape.fill"; case .connections: "link"; case .clock: "clock.fill"; case .worship: "sparkles"; case .habits: "checkmark.seal.fill"
        case .history: "chart.bar.fill"; case .companion: "face.smiling"; case .youtube: "play.rectangle.fill"
        }
    }
}

@MainActor @Observable
final class SettingsNavigation { var page: SettingsPage? = .general }

@MainActor
final class SettingsWindow {
    private let model: AppModel
    private let navigation = SettingsNavigation()
    private var window: NSWindow?

    init(model: AppModel) { self.model = model }

    func show(_ page: SettingsPage) {
        navigation.page = page
        if window == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 780, height: 640),
                             styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false)
            w.title = "إعدادات جزيرة"
            w.isReleasedWhenClosed = false
            w.contentMinSize = NSSize(width: 700, height: 480)
            w.contentView = NSHostingView(rootView: SettingsRoot(model: model, navigation: navigation))
            w.center()
            window = w
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }
}

struct SettingsRoot: View {
    let model: AppModel
    @Bindable var navigation: SettingsNavigation

    var body: some View {
        NavigationSplitView {
            List(SettingsPage.allCases, selection: $navigation.page) { Label($0.title, systemImage: $0.symbol) }
                .navigationSplitViewColumnWidth(170)
        } detail: {
            SettingsDetail(model: model, page: navigation.page ?? .general)
        }
        .environment(\.layoutDirection, .rightToLeft)
        .environment(\.locale, Locale(identifier: "ar_EG@numbers=latn"))
    }
}

struct SettingsDetail: View {
    let model: AppModel
    let page: SettingsPage
    var body: some View {
        Group {
            switch page {
            case .general: GeneralPage(model: model)
            case .connections: ConnectionsPage(model: model)
            case .clock: ClockPage(model: model)
            case .worship: WorshipPage(model: model)
            case .habits: HabitsPage(model: model)
            case .history: HistoryPage(model: model)
            case .companion: CompanionPage(model: model)
            case .youtube: ChannelsPage(model: model)
            }
        }
        .formStyle(.grouped)
        .font(.ui(size: 13))
        .navigationTitle(page.title)
    }
}

// MARK: General

private struct GeneralPage: View {
    @Bindable var model: AppModel
    var body: some View {
        Form {
            Section("الشكل") {
                Picker("شكل الـ island", selection: $model.prefs.look) { ForEach(Look.allCases, id: \.self) { Text($0.name) } }.pickerStyle(.segmented)
                Toggle("خط الأفق تحت النوتش", isOn: $model.prefs.horizon)
            }
            Section("«يومي» بيعرض") {
                ForEach(HomeWidget.allCases, id: \.self) { w in
                    Toggle(w.name, isOn: Binding(get: { !model.prefs.hiddenWidgets.contains(w) },
                                                 set: { if $0 { model.prefs.hiddenWidgets.remove(w) } else { model.prefs.hiddenWidgets.insert(w) } }))
                }
            }
            Section("الكيبورد") {
                Toggle(isOn: $model.prefs.shortcut.isEnabled) { Text("افتح جزيرة باختصار"); Text("بيفتح «يومي» والمؤشر في خانة التاسك. Esc بيقفل.") }
                LabeledContent {
                    ShortcutRecorder(model: model)
                } label: {
                    Text("الاختصار")
                    if model.shortcutFailed { Text("الماك رفض الاختصار ده. جرّب غيره.").foregroundStyle(Color.bad) }
                }
            }
            Section("مواقيت الصلاة") {
                Picker("المدينة", selection: $model.prefs.cityID) { ForEach(City.all) { Text($0.name).tag($0.id) } }
            }
            Section("رمضان والتاريخ الهجري") {
                Toggle(isOn: $model.prefs.ramadan) { Text("وضع رمضان"); Text("بيشتغل لوحده في رمضان: عدّاد للفطار والسحور، وأحاديث عن الصيام. وتنبيه الفطار والسحور ماشي مع تنبيه وقت الصلاة.") }
                Picker(selection: $model.prefs.hijriShift) { Text("قبل بيوم").tag(-1); Text("زي الحساب").tag(0); Text("بعد بيوم").tag(1) } label: { Text("بداية الشهر"); Text("الحساب بتقويم أم القرى. لو الرؤية عندك فرقت، عدّلها من هنا.") }.pickerStyle(.segmented)
            }
            Section("التنبيهات") {
                Toggle("وقت الصلاة", isOn: $model.prefs.prayerAlerts)
                Toggle("أول ما وقت التاسك يبدأ", isOn: $model.prefs.taskAlerts)
                Toggle("قبل مواعيد الكالندر بـ 10 دقايق", isOn: $model.prefs.eventAlerts)
                Toggle("الشحن والبطارية الضعيفة", isOn: $model.prefs.batteryAlerts)
                Toggle("توصيل السماعات", isOn: $model.prefs.headphoneAlerts)
                Toggle(isOn: $model.prefs.airDropAlerts) {
                    Text("وصول ملف AirDrop")
                    Text("الماك هيطلب إذن يقرا فولدر التنزيلات.")
                }
            }
            Section("الحافظة") {
                Toggle(isOn: $model.prefs.keepsClipboard) { Text("احفظ اللي بنسخه"); Text("في الذاكرة بس، وبيتمسح لما تقفل التطبيق. كلمات السر مش بتتسجل.") }
                Toggle(isOn: $model.prefs.cleansLinks) { Text("نضّف اللينكات من التتبع"); Text("بيشيل utm وfbclid وأمثالهم أول ما تنسخ اللينك.") }.disabled(!model.prefs.keepsClipboard)
            }
            Section {
                Toggle("افتح مع تشغيل الماك", isOn: Binding(get: { model.launchesAtLogin }, set: model.setLaunchesAtLogin))
                Button("اقفل جزيرة") { NSApp.terminate(nil) }
            }
        }
    }
}

// MARK: Connections

private struct ConnectionsPage: View {
    @Bindable var model: AppModel
    @State private var copied: String?
    @State private var claude: String?

    var body: some View {
        let r = model.reminders
        Form {
            Section("تذكيرات Apple") {
                Toggle(isOn: Binding(get: { model.prefs.showsReminders }, set: { on in
                    if on, !r.hasAccess, !r.isDenied { r.requestAccess { model.prefs.showsReminders = r.hasAccess } } else { model.prefs.showsReminders = on }
                })) {
                    Text("اعرض التذكيرات مع التاسكات")
                    Text("اللي ليها ساعة على الخط، والباقي تحته. اللي تعلّم عليه بيتعلّم على الآيفون لو القايمة على iCloud.")
                }
                .disabled(r.isDenied)
                if r.isDenied {
                    LabeledContent("الإذن مقفول من إعدادات الماك") {
                        Button("افتح الإعدادات") { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Reminders")!) }
                    }
                }
                if model.prefs.showsReminders, r.hasAccess {
                    ForEach(r.lists) { l in
                        Toggle(isOn: Binding(get: { !model.prefs.hiddenReminderLists.contains(l.id) },
                                             set: { if $0 { model.prefs.hiddenReminderLists.remove(l.id) } else { model.prefs.hiddenReminderLists.insert(l.id) } })) {
                            HStack(spacing: 7) { Circle().fill(l.color).frame(width: 9, height: 9); Text(l.title) }
                        }
                        // Else a task added there would vanish.
                        .disabled(l.id == model.prefs.newTaskList)
                    }
                    Picker(selection: Binding(get: { r.lists.contains { $0.id == model.prefs.newTaskList } ? model.prefs.newTaskList : "" }, set: { id in
                        model.prefs.hiddenReminderLists.remove(id)
                        model.prefs.newTaskList = id
                    })) {
                        Text("جزيرة").tag("")
                        ForEach(r.lists.filter(\.canAdd)) { Text($0.title).tag($0.id) }
                    } label: { Text("التاسك الجديدة تتحفظ في"); Text("في التذكيرات بيتحفظ وقت البداية بس، لأن التذكير ملوش نهاية.") }
                }
            }
            Section("الـAI") {
                Toggle(isOn: $model.prefs.mcp) {
                    Text("اسمح لتطبيقات الـAI تستخدم جزيرة")
                    Text("زي Claude على الماك، عن طريق MCP. تقدر تقرا المواقيت والتاسكات والأوقات المشغولة من غير أسماء المواعيد، وتضيف تاسكات وتعلّم عليها، وتشغّل التركيز، وتطلّع تنبيه. ما تقدرش تمسح حاجة. اللي بتقراه بيوصل لشركة الـAI اللي بتستخدمه.")
                }
                if model.prefs.mcp {
                    if Self.program.contains("/AppTranslocation/") {
                        Text("انقل جزيرة لفولدر Applications وافتحها من هناك الأول، عشان مكانها ما يتغيرش.").foregroundStyle(Color.bad)
                    } else {
                        setup("Claude Code", "انسخ الأمر وشغّله في الترمنال.", Self.command)
                        if FileManager.default.fileExists(atPath: Self.claudeFile.deletingLastPathComponent().path) {
                            LabeledContent { Button("اربط") { claude = Self.connectClaude() } } label: {
                                Text(verbatim: "\u{200F}Claude Desktop")
                                Text(claude ?? "بيضيف جزيرة لملف إعداد Claude، وبيسيب الباقي زي ما هو.")
                            }
                        }
                        setup("تطبيق تاني بيدعم MCP", "انسخ الإعداد. لو ملف التطبيق فيه mcpServers، ضيف جزء gezira جواه.", Self.config)
                    }
                }
            }
        }
    }

    private func setup(_ name: String, _ help: String, _ text: String) -> some View {
        LabeledContent {
            Button(copied == name ? "اتنسخ" : "انسخ") {
                NSPasteboard.general.clearContents()
                NSPasteboard.general.setString(text, forType: .string)
                copied = name
            }
        } label: { Text(verbatim: "\u{200F}" + name); Text(help) }
    }

    private static let program = Bundle.main.executablePath ?? ""
    private static var command: String { "claude mcp add --scope user gezira -- '\(program.replacingOccurrences(of: "'", with: "'\\''"))' --mcp" }
    private static let claudeFile = JSONFile<Int>.folder.deletingLastPathComponent().appendingPathComponent("Claude/claude_desktop_config.json")

    /// What to tell the user.
    private static func connectClaude() -> String {
        let exists = FileManager.default.fileExists(atPath: claudeFile.path), old = try? Data(contentsOf: claudeFile)
        guard !exists || old != nil, let new = try? MCP.settings(old, adding: program) else { return "ملف إعداد Claude فيه خطأ ومش مقروء، فما غيّرتش فيه حاجة. صلّحه من Claude: الإعدادات، Developer، ثم Edit Config." }
        do {
            if let old { try old.write(to: claudeFile.deletingPathExtension().appendingPathExtension("before-gezira.json"), options: .atomic) }
            try new.write(to: claudeFile, options: .atomic)
            // It can hold other servers' keys.
            for f in [claudeFile, claudeFile.deletingPathExtension().appendingPathExtension("before-gezira.json")] { try? FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: f.path) }
            return "اتربط. اقفل Claude خالص (⌘Q) وافتحه تاني."
        } catch { return "ما قدرتش أكتب في ملف إعداد Claude." }
    }

    private static var config: String {
        let o: [String: Any] = ["mcpServers": ["gezira": ["command": program, "args": ["--mcp"]]]]
        return (try? JSONSerialization.data(withJSONObject: o, options: [.prettyPrinted, .withoutEscapingSlashes])).map { String(decoding: $0, as: UTF8.self) } ?? ""
    }
}

// MARK: Clock

private let swatches: [UInt32] = [0x5FD08A, 0x4FC3D9, 0x3E8BFF, 0x7B6CFF, 0xB56CFF, 0xFF5C7A, 0xFF6B4A, 0xF2A33A, 0xFFD466, 0xB59A6A, 0xFFFFFF]

private struct Swatches: View {
    @Binding var color: UInt32
    var skyOption = false
    var body: some View {
        HStack(spacing: 7) {
            if skyOption {
                dot(0) { Circle().fill(AngularGradient(colors: Prayer.allCases.map(\.sky) + [Prayer.fajr.sky], center: .center)) }.help("مع لون السما")
            }
            ForEach(swatches, id: \.self) { c in dot(c) { Circle().fill(Color(hex: c)) } }
        }
    }
    private func dot(_ c: UInt32, @ViewBuilder _ fill: () -> some View) -> some View {
        Button { color = c } label: {
            fill().frame(width: 18, height: 18).overlay { Circle().strokeBorder(.secondary.opacity(0.4), lineWidth: 0.5) }
                .padding(3).overlay { if color == c { Circle().strokeBorder(.primary, lineWidth: 2) } }
        }
        .buttonStyle(.plain).accessibilityLabel(c == 0 ? "لون السما" : String(format: "#%06X", c)).accessibilityAddTraits(color == c ? .isSelected : [])
    }
}

private struct ClockPage: View {
    @Bindable var model: AppModel
    var body: some View {
        Form {
            Section("شكل الساعة") {
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 150), spacing: 12)], spacing: 12) {
                    ForEach(ClockStyle.allCases, id: \.self) { s in
                        let on = model.prefs.clockStyle == s
                        Button { model.prefs.clockStyle = s } label: {
                            VStack(spacing: 6) {
                                ClockFace(prefs: model.prefs, style: s, date: model.now, sky: model.sky).padding(12).frame(height: 126)
                                    .foregroundStyle(Color.ink).environment(\.colorScheme, .dark)
                                    .background(.black, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                                    .overlay { RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(on ? Color.accentColor : .clear, lineWidth: 3) }
                                Text(s.name).font(.callout).fontWeight(on ? .semibold : .regular)
                            }
                            .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain).accessibilityLabel(s.name).accessibilityAddTraits(on ? .isSelected : [])
                    }
                }
                .padding(.vertical, 6)
            }
            Section("اللون والخط") {
                LabeledContent("اللون") { Swatches(color: $model.prefs.clockColor, skyOption: true) }
                Picker("الخط", selection: $model.prefs.clockFont) { ForEach(ClockFont.allCases, id: \.self) { Text($0.name) } }.pickerStyle(.segmented)
            }
        }
    }
}

// MARK: Worship

private struct DeleteButton: View {
    let name: String
    let action: () -> Void
    var body: some View {
        Button(role: .destructive, action: action) { Image(systemName: "minus.circle.fill").foregroundStyle(.red) }.buttonStyle(.plain).accessibilityLabel("امسح \(name)")
    }
}

private struct CountStepper: View {
    @Binding var value: Int
    let range: ClosedRange<Int>
    let unit: String
    var body: some View {
        HStack(spacing: 6) {
            Text(verbatim: "\u{200F}\(value) \(unit)").monospacedDigit().foregroundStyle(.secondary).fixedSize()
            Stepper(unit, value: $value, in: range).labelsHidden()
        }
        .fixedSize()
    }
}

private struct WorshipPage: View {
    @Bindable var model: AppModel
    @State private var newDhikr = ""
    @State private var newCount = 10
    @State private var newExtra = ""

    var body: some View {
        Form {
            Section {
                ForEach($model.records.adhkar) { $d in
                    HStack {
                        Toggle(d.text, isOn: $d.isEnabled).toggleStyle(.checkbox)
                        Spacer()
                        CountStepper(value: $d.count, range: 1...1000, unit: "مرة")
                        DeleteButton(name: d.text) { model.records.adhkar.removeAll { $0.id == d.id } }
                    }
                }
                HStack {
                    TextField("ذكر جديد", text: $newDhikr, prompt: Text("ذكر جديد")).labelsHidden().onSubmit(addDhikr)
                    CountStepper(value: $newCount, range: 1...1000, unit: "مرة")
                    Button("ضيف", action: addDhikr).disabled(newDhikr.isEmpty)
                }
            } header: { Text("الأذكار") } footer: {
                HStack {
                    Text("السبحة بتمشي على اللي عليه علامة بالترتيب. النهارده: \(model.records.tasbeehLog[model.today] ?? 0) تسبيحة.")
                    Spacer()
                    Button("رجّع الأذكار الأصلية") { model.records.adhkar = Dhikr.defaults; model.restartTasbeeh() }.buttonStyle(.link)
                }
            }
            Section("عبادات زيادة") {
                ForEach(model.records.extras) { e in
                    HStack { Text(e.name); Spacer(); DeleteButton(name: e.name) { model.records.extras.removeAll { $0.id == e.id } } }
                }
                HStack {
                    TextField("عبادة جديدة", text: $newExtra, prompt: Text("مثلًا: قيام الليل")).onSubmit(addExtra)
                    Button("ضيف", action: addExtra).disabled(newExtra.isEmpty)
                }
            }
        }
    }
    private func addDhikr() { guard !newDhikr.isEmpty else { return }; model.records.adhkar.append(Dhikr(newDhikr, newCount, true)); newDhikr = "" }
    private func addExtra() { guard !newExtra.isEmpty else { return }; model.records.extras.append(ExtraWorship(name: newExtra)); newExtra = "" }
}

// MARK: Habits

private struct StatTile: View {
    let title: String, value: String, symbol: String
    let color: Color
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Label(title, systemImage: symbol).font(.caption).foregroundStyle(color)
            Text(verbatim: value).font(.title2.bold()).monospacedDigit()
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(12)
        .background(color.opacity(0.14), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .accessibilityElement(children: .combine)
    }
}

private let shortDay: DateFormatter = {
    let f = DateFormatter(); f.locale = Locale(identifier: "ar_EG@numbers=latn"); f.dateFormat = "d MMM"; return f
}()

private let axisDay: DateFormatter = {
    let f = DateFormatter(); f.locale = Locale(identifier: "en_US_POSIX"); f.dateFormat = "d/M"; return f
}()

private struct HabitsPage: View {
    @Bindable var model: AppModel
    @State private var name = ""
    @State private var symbol = "star.fill"
    @State private var color = swatches[2]
    @State private var target = 1
    private let symbols = ["star.fill", "drop.fill", "figure.run", "book.fill", "bed.double.fill", "fork.knife", "pills.fill", "brain.head.profile", "pencil", "leaf.fill", "dumbbell.fill", "phone.down.fill", "banknote.fill", "heart.fill"]

    var body: some View {
        let r = model.records, days = DayKey.last(30, endingAt: model.now), n = max(1, r.habits.count)
        let average = days.reduce(0.0) { t, d in t + r.habits.reduce(0) { $0 + r.habitProgress($1, d) } } / Double(30 * n)
        Form {
            Section {
                HStack(spacing: 10) {
                    StatTile(title: "النهارده", value: "\(r.habits.filter { r.habitProgress($0, model.today) >= 1 }.count)/\(r.habits.count)", symbol: "checkmark.circle.fill", color: .green)
                    StatTile(title: "أطول سلسلة شغالة", value: ArabicText.days(r.habits.map { r.habitStreak($0, today: model.now) }.max() ?? 0), symbol: "flame.fill", color: .orange)
                    StatTile(title: "آخر 30 يوم", value: "\(Int((average * 100).rounded()))%", symbol: "chart.line.uptrend.xyaxis", color: .blue)
                }
                Picker("شكل الجرافات", selection: $model.prefs.chartStyle) { ForEach(ChartStyle.allCases, id: \.self) { Text($0.name) } }.pickerStyle(.segmented)
            }
            Section("آخر 30 يوم") {
                if r.habits.isEmpty { Text("ضيف عادة تحت وهيظهر تقدّمك هنا.").foregroundStyle(.secondary) } else {
                    Chart {
                        ForEach(r.habits) { h in
                            ForEach(days, id: \.self) { d in
                                LineMark(x: .value("اليوم", DayKey.date(d)!, unit: .day), y: .value("النسبة", r.habitProgress(h, d) * 100), series: .value("العادة", h.id.uuidString))
                                    .foregroundStyle(Color(hex: h.color)).interpolationMethod(.monotone).lineStyle(StrokeStyle(lineWidth: 2, lineCap: .round))
                            }
                        }
                    }
                    .chartYScale(domain: 0...100)
                    .chartYAxis { AxisMarks(values: [0, 50, 100]) { v in AxisGridLine(); AxisValueLabel { Text(verbatim: "\(v.as(Int.self) ?? 0)%") } } }
                    .chartXAxis { AxisMarks(values: .stride(by: .day, count: 7)) { v in AxisGridLine(); AxisValueLabel { if let d = v.as(Date.self) { Text(verbatim: axisDay.string(from: d)) } } } }
                    .frame(height: 170).environment(\.layoutDirection, .leftToRight)
                    HStack(spacing: 14) { ForEach(r.habits) { h in HStack(spacing: 5) { Circle().fill(Color(hex: h.color)).frame(width: 8, height: 8); Text(h.name) }.font(.caption) } }
                }
            }
            Section("عاداتك") {
                ForEach($model.records.habits) { $h in
                    HStack(spacing: 10) {
                        Image(systemName: h.symbol).foregroundStyle(.white).frame(width: 28, height: 28).background(Color(hex: h.color), in: RoundedRectangle(cornerRadius: 7, style: .continuous))
                        VStack(alignment: .leading) {
                            Text(h.name)
                            Text(verbatim: "\(ArabicText.days(r.habitStreak(h, today: model.now))) ورا بعض").font(.caption).foregroundStyle(.secondary).opacity(r.habitStreak(h, today: model.now) > 0 ? 1 : 0)
                        }
                        Spacer()
                        CountStepper(value: $h.target, range: 1...50, unit: "مرة في اليوم")
                        DeleteButton(name: h.name) { model.records.habits.removeAll { $0.id == h.id } }
                    }
                }
            }
            Section("عادة جديدة") {
                TextField("الاسم", text: $name, prompt: Text("مثلًا: مشي نص ساعة"))
                LabeledContent("الأيقونة") {
                    HStack(spacing: 4) {
                        ForEach(symbols, id: \.self) { s in
                            Button { symbol = s } label: { Image(systemName: s).font(.ui(size: 13)).frame(width: 25, height: 25).background(symbol == s ? Color.accentColor.opacity(0.3) : .clear, in: RoundedRectangle(cornerRadius: 6)).contentShape(Rectangle()) }.buttonStyle(.plain)
                        }
                    }
                }
                LabeledContent("اللون") { Swatches(color: $color) }
                Stepper(value: $target, in: 1...50) { Text("\(target) مرة في اليوم").monospacedDigit() }
                Button("ضيف العادة") { model.records.habits.append(Habit(name: name, symbol: symbol, color: color, target: target)); name = ""; target = 1 }.disabled(name.trimmingCharacters(in: .whitespaces).isEmpty)
            }
        }
    }
}

// MARK: History

private struct HistoryPage: View {
    let model: AppModel
    enum Kind: CaseIterable { case worship, tasks, focus
        var title: String { switch self { case .worship: "الصلوات والعبادات"; case .tasks: "التاسكس"; case .focus: "التركيز" } } }
    enum Period: CaseIterable { case week, month, quarter, all
        var title: String { switch self { case .week: "أسبوع"; case .month: "شهر"; case .quarter: "3 شهور"; case .all: "من البداية" } } }
    @State private var kind = Kind.worship
    @State private var period = Period.week

    private struct Bar: Identifiable { let day: Date, value: Double, part: Int; var id: String { "\(day.timeIntervalSince1970)-\(part)" } }

    private var days: [String] {
        switch period {
        case .week: return DayKey.last(7, endingAt: model.now)
        case .month: return DayKey.last(30, endingAt: model.now)
        case .quarter: return DayKey.last(90, endingAt: model.now)
        case .all:
            guard let first = model.records.firstDay.flatMap(DayKey.date) else { return DayKey.last(7, endingAt: model.now) }
            let n = DayKey.calendar.dateComponents([.day], from: first, to: model.now).day ?? 0
            return DayKey.last(max(7, n + 2), endingAt: model.now)
        }
    }

    var body: some View {
        let r = model.records, days = days
        let first = Color.green, second = Color.cyan
        let bars: [Bar] = days.flatMap { d -> [Bar] in
            let x = DayKey.date(d)!
            switch kind {
            case .worship: return [Bar(day: x, value: Double(r.prayersDone(d)), part: 0), Bar(day: x, value: Double(r.extrasDone(d)), part: 1)]
            case .tasks: return [Bar(day: x, value: Double(r.tasks.filter { $0.day == d && $0.isDone }.count), part: 0)]
            case .focus: return [Bar(day: x, value: Double(r.focusLog[d]?.minutes ?? 0), part: 0)]
            }
        }
        Form {
            Section {
                Picker("السجل", selection: $kind) { ForEach(Kind.allCases, id: \.self) { Text($0.title) } }.pickerStyle(.segmented).labelsHidden()
                Picker("الفترة", selection: $period) { ForEach(Period.allCases, id: \.self) { Text($0.title) } }.pickerStyle(.segmented)
            }
            Section {
                HStack(spacing: 10) { tiles(r, days) }
                Chart(bars) { b in
                    BarMark(x: .value("اليوم", b.day, unit: .day), y: .value("العدد", b.value)).foregroundStyle(b.part == 0 ? first : second)
                }
                .chartXAxis { AxisMarks(values: .stride(by: .day, count: max(1, days.count / 6))) { v in AxisGridLine(); AxisValueLabel { if let d = v.as(Date.self) { Text(verbatim: axisDay.string(from: d)) } } } }
                .frame(height: 190).environment(\.layoutDirection, .leftToRight)
                if kind == .worship {
                    HStack(spacing: 14) {
                        ForEach([("الصلوات", first), ("عبادات زيادة", second)], id: \.0) { n, c in HStack(spacing: 5) { Circle().fill(c).frame(width: 8, height: 8); Text(n) }.font(.caption) }
                    }
                }
            }
            Section("يوم بيوم") {
                ForEach(days.reversed().prefix(60), id: \.self) { d in
                    HStack {
                        Text(verbatim: shortDay.string(from: DayKey.date(d)!))
                        Spacer()
                        switch kind {
                        case .worship:
                            ForEach(Prayer.obligatory, id: \.self) { p in
                                let on = r.isDone(p.recordID, d)
                                VStack(spacing: 2) { Image(systemName: on ? "checkmark.circle.fill" : "circle").foregroundStyle(on ? first : .secondary); Text(p.name).font(.caption2).foregroundStyle(.secondary) }
                                    .accessibilityElement(children: .ignore).accessibilityLabel(p.name).accessibilityValue(on ? "صليتها" : "لا")
                            }
                            Label("\(r.extrasDone(d))", systemImage: "sparkles").foregroundStyle(second).monospacedDigit().frame(width: 46)
                        case .tasks:
                            let all = r.tasks.filter { $0.day == d }
                            Text(verbatim: "\(all.filter(\.isDone).count)/\(all.count)").monospacedDigit().foregroundStyle(.secondary)
                        case .focus:
                            let f = r.focusLog[d] ?? FocusDay()
                            Text(verbatim: "\(f.minutes) د · \(f.sessions) جلسة").monospacedDigit().foregroundStyle(.secondary)
                        }
                    }
                }
            }
        }
    }

    @ViewBuilder private func tiles(_ r: Records, _ days: [String]) -> some View {
        switch kind {
        case .worship:
            StatTile(title: "من الصلوات اتعلّم عليها", value: "\(days.reduce(0) { $0 + r.prayersDone($1) } * 100 / (days.count * 5))%", symbol: "checkmark.seal.fill", color: .green)
            StatTile(title: "ورا بعض بالخمس صلوات", value: ArabicText.days(r.prayerStreak(today: model.now)), symbol: "flame.fill", color: .orange)
            StatTile(title: "عبادة زيادة خلصتها", value: "\(days.reduce(0) { $0 + r.extrasDone($1) })", symbol: "sparkles", color: .cyan)
        case .tasks:
            let all = r.tasks.filter { days.contains($0.day) }, done = all.filter(\.isDone).count
            StatTile(title: "خلصت", value: "\(done)", symbol: "checkmark.circle.fill", color: .green)
            StatTile(title: "من اللي كتبته", value: all.isEmpty ? "0%" : "\(done * 100 / all.count)%", symbol: "percent", color: .blue)
        case .focus:
            let f = days.compactMap { r.focusLog[$0] }
            StatTile(title: "وقت التركيز", value: ArabicText.duration(minutes: f.reduce(0) { $0 + $1.minutes }), symbol: "timer", color: .green)
            StatTile(title: "جلسات", value: "\(f.reduce(0) { $0 + $1.sessions })", symbol: "number", color: .blue)
            StatTile(title: "أيام وصلت للهدف", value: "\(f.filter { $0.minutes >= model.prefs.focus.dailyGoal }.count)", symbol: "target", color: .orange)
        }
    }
}

// MARK: Companion

private struct CompanionPage: View {
    @Bindable var model: AppModel
    var body: some View {
        let c = model.prefs.companion
        Form {
            Section {
                Toggle(isOn: $model.prefs.companion.isEnabled) { Text("شغّال"); Text("بيطلع كل شوية بذكر أو تذكير، وبيقولك صباح الخير.") }
                HStack {
                    HStack(spacing: 8) { MovingSymbol(symbol: c.symbol, motion: c.motion).foregroundStyle(Color(hex: c.color)); Text("صلِّ على النبي ﷺ").foregroundStyle(.white) }
                        .fontWeight(.semibold).padding(.horizontal, 16).frame(height: 34).background(.black, in: Capsule())
                    Spacer()
                    Button("جرّب دلوقتي", action: model.showCompanion)
                }
            }
            Section("الأيقونة") {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible()), count: 8), spacing: 8) {
                    ForEach(Companion.symbols, id: \.self) { s in
                        let on = c.symbol == s
                        Button { model.prefs.companion.symbol = s } label: {
                            Image(systemName: s).font(.ui(size: 15)).foregroundStyle(on ? .black : Color(hex: c.color)).frame(width: 36, height: 36)
                                .background(on ? Color(hex: c.color) : Color(white: 0.16), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                        }
                        .buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
                    }
                }
                .padding(.vertical, 4)
            }
            Section("اللون والحركة") {
                LabeledContent("اللون") { Swatches(color: $model.prefs.companion.color) }
                Picker("الحركة", selection: $model.prefs.companion.motion) { ForEach(Companion.Motion.allCases, id: \.self) { Text($0.name) } }.pickerStyle(.segmented)
                Picker("بيطلع كل", selection: $model.prefs.companion.minutes) { ForEach([5, 10, 15, 30, 45, 60, 120], id: \.self) { Text("\($0) دقيقة") } }
            }
        }
    }
}

// MARK: YouTube channels

private struct ChannelsPage: View {
    @Bindable var model: AppModel
    @State private var link = ""
    @State private var topic = ""
    @State private var message = ""
    @State private var isAdding = false

    var body: some View {
        Form {
            Section {
                ForEach($model.prefs.channels) { $c in
                    HStack {
                        Text(c.name)
                        Spacer()
                        TextField("القسم", text: $c.topic).labelsHidden().frame(width: 120)
                        DeleteButton(name: c.name) { model.prefs.channels.removeAll { $0.id == c.id } }
                    }
                }
            } header: { Text("القنوات") } footer: { Text("أحدث فيديوهات القنوات دي بتظهر في النوتش. مش محتاج حساب ولا مفتاح.") }
            Section("قناة جديدة") {
                TextField("لينك القناة أو اسمها", text: $link, prompt: Text(verbatim: "@channel"))
                TextField("القسم", text: $topic, prompt: Text("مثلًا: قرآن"))
                HStack {
                    Button(isAdding ? "بيدوّر…" : "ضيف القناة", action: add).disabled(isAdding || link.isEmpty)
                    Text(message).foregroundStyle(.secondary)
                }
            }
        }
    }

    private func add() {
        isAdding = true; message = ""
        Task {
            let found = await model.youtube.resolveChannel(link, topic: topic.isEmpty ? "تاني" : topic)
            isAdding = false
            guard let found else { message = "ملقتش القناة. اتأكد من اللينك أو اكتبها @الاسم."; return }
            if model.prefs.channels.contains(where: { $0.id == found.id }) { message = "القناة دي موجودة."; return }
            model.prefs.channels.append(found)
            link = ""; message = "اتضافت \(found.name)"
        }
    }
}
