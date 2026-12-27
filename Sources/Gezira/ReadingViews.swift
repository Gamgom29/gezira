import GeziraCore
import SwiftUI

enum ReadingPage: Hashable {
    case daily, adhkar(DhikrSet)
    static let all: [ReadingPage] = [.daily] + DhikrSet.allCases.map(ReadingPage.adhkar)
    var title: String { switch self { case .daily: "آية وحديث"; case .adhkar(let s): s.name } }
}

/// One quiet line in the sky: the adhkar when it is their time, else the verse of the day, and its hadith from Asr on.
struct ReadingLine: View {
    let model: AppModel

    var body: some View {
        // On the side the sun is not.
        let sunIsLeft = model.scene.x < model.openSize.width / 2
        HStack(spacing: 8) {
            if !sunIsLeft { Spacer(minLength: 0) }
            if let set = model.dueAdhkar {
                pill(set.name, symbol: "book.closed.fill", color: model.sky) { model.read(.adhkar(set)) }
                pill("آية وحديث اليوم") { model.read(.daily) }
            } else if model.now < model.schedule.today[.asr] {
                pill(Readings.all.verse(on: model.now).text) { model.read(.daily) }
            } else {
                pill(Readings.all.hadith(on: model.now).title) { model.read(.daily) }
            }
            if sunIsLeft { Spacer(minLength: 0) }
        }
        .padding(.horizontal, 22)
    }

    /// The sky is bright near the horizon, so the words bring their own shade.
    private func pill(_ text: String, symbol: String? = nil, color: Color = .ink, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 6) {
                if let symbol { Image(systemName: symbol).font(.system(size: 11)) }
                Text(text).lineLimit(1)
            }
            .font(.system(size: 13.5, weight: .medium)).foregroundStyle(color)
            .padding(.horizontal, 10).frame(height: 28)
            .background(model.prefs.look == .sky ? Color.black.opacity(0.34) : .raised, in: Capsule())
            .contentShape(Capsule())
        }
        .buttonStyle(.plain).fixedSize().help("افتح التفسير والشرح")
    }
}

struct ReadingView: View {
    let model: AppModel
    let page: ReadingPage

    var body: some View {
        VStack(spacing: 12) {
            HStack {
                Segments(items: ReadingPage.all, selection: Binding { page } set: { model.reading = $0 }, title: \.title)
                Spacer()
                Button("النهارده") { model.reading = nil }.buttonStyle(IslandButtonStyle()).font(.system(size: 12, weight: .semibold))
            }
            switch page {
            case .daily: DailyReading(model: model)
            case .adhkar(let set): AdhkarReader(model: model, set: set).id(set)
            }
        }
    }
}

private struct DailyReading: View {
    let model: AppModel
    var body: some View {
        let v = Readings.all.verse(on: model.now), h = Readings.all.hadith(on: model.now)
        HStack(alignment: .top, spacing: 24) {
            column(v.text, size: 21, note: v.reference, heading: "التفسير الميسر", detail: v.meaning, source: "QuranEnc.com، نسخة \(Readings.all.tafsirVersion)", link: v.link)
            Rule()
            column(h.text, size: 16, note: "\(h.from)، \(h.grade)", heading: "الشرح", detail: h.explanation, source: "HadeethEnc.com، بتاريخ \(Readings.all.fetched)", link: h.link)
        }
    }

    private func column(_ text: String, size: CGFloat, note: String, heading: String, detail: String, source: String, link: URL) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            ScrollView(showsIndicators: false) {
                VStack(alignment: .leading, spacing: 8) {
                    Text(text).font(.system(size: size, weight: .medium)).lineSpacing(5)
                    Text(note).font(.system(size: 12.5, weight: .semibold)).foregroundStyle(model.sky)
                    Text("\(Text(heading).fontWeight(.semibold)): \(detail)").font(.system(size: 13.5)).lineSpacing(3).foregroundStyle(Color.ink2)
                }
                .textSelection(.enabled).frame(maxWidth: .infinity, alignment: .leading)
            }
            SourceLink(text: source, link: link)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

private struct SourceLink: View {
    let text: String
    let link: URL
    var body: some View {
        Button { NSWorkspace.shared.open(link) } label: {
            Text(verbatim: "المصدر: \u{2067}\(text)\u{2069}").font(.system(size: 11.5)).foregroundStyle(Color.ink2).underline().contentShape(Rectangle())
        }
        .buttonStyle(.plain).help(link.absoluteString)
    }
}

/// One dhikr at a time. Tapping it or the ring counts, and the last tap brings the next one.
private struct AdhkarReader: View {
    let model: AppModel
    let set: DhikrSet
    @State private var chosen: Int?
    @State private var showsHadith = false

    var body: some View {
        let all = Readings.all[set], key = model.dhikrKey(set), next = model.records.nextDhikr(key, all, model.today)
        if let i = chosen ?? next {
            let d = all[i], said = model.records.dhikrCount(key, i, model.today), h = Readings.all.hadith(d.hadith)
            HStack(spacing: 26) {
                VStack(alignment: .leading, spacing: 8) {
                    GeometryReader { g in ScrollView(showsIndicators: false) {
                        VStack(alignment: .leading, spacing: 8) {
                            if showsHadith, let h {
                                Text(h.text).font(.system(size: 14.5, weight: .medium)).lineSpacing(4)
                                Text(h.explanation).font(.system(size: 13)).lineSpacing(3).foregroundStyle(Color.ink2)
                            } else {
                                Text(d.text).font(.system(size: d.text.count > 330 ? 17 : d.text.count > 150 ? 19 : 25, weight: .medium)).lineSpacing(6)
                            }
                        }
                        // A short one sits level with the ring.
                        .frame(maxWidth: .infinity, minHeight: g.size.height, alignment: .leading)
                    } }
                    .contentShape(Rectangle()).onTapGesture { if !showsHadith { count(i) } }
                    if let h {
                        HStack(spacing: 14) {
                            Button(showsHadith ? "ارجع للذكر" : "الحديث وشرحه") { showsHadith.toggle() }.buttonStyle(IslandButtonStyle()).font(.system(size: 12, weight: .semibold))
                            Text(verbatim: "\(h.from)، \(h.grade)").font(.system(size: 12.5, weight: .semibold)).foregroundStyle(model.sky).lineLimit(1)
                            Spacer(minLength: 0)
                            SourceLink(text: d.isQuran ? "QuranEnc.com، HadeethEnc.com" : "HadeethEnc.com، بتاريخ \(Readings.all.fetched)", link: h.link).fixedSize()
                        }
                    }
                }
                VStack(spacing: 10) {
                    Button { count(i) } label: {
                        ZStack {
                            ProgressRing(value: Double(said) / Double(d.times), color: model.sky, width: 6)
                            if said >= d.times { Image(systemName: "checkmark").font(.system(size: 30, weight: .bold)).foregroundStyle(model.sky) }
                            else {
                                VStack(spacing: 0) {
                                    Text(verbatim: "\(said)").font(.system(size: 32, weight: .bold, design: .rounded)).monospacedDigit()
                                    Text(verbatim: "من \(d.times)").font(.system(size: 12)).foregroundStyle(Color.ink2)
                                }
                            }
                        }
                        .frame(width: 108, height: 108).contentShape(Circle())
                    }
                    .buttonStyle(.plain).accessibilityLabel(d.text).accessibilityValue("\(said) من \(d.times)")
                    HStack(spacing: 4) {
                        IconButton(symbol: "chevron.right", label: "اللي قبله", size: 13, frame: 28) { go(i - 1) }.disabled(i == 0).opacity(i == 0 ? 0.35 : 1)
                        Text(verbatim: "\(i + 1) / \(all.count)").font(.system(size: 12.5, weight: .semibold)).monospacedDigit().frame(width: 50)
                        IconButton(symbol: "chevron.left", label: "اللي بعده", size: 13, frame: 28) { go(i + 1) }.disabled(i == all.count - 1).opacity(i == all.count - 1 ? 0.35 : 1)
                    }
                }
                .frame(width: 130)
            }
        } else {
            VStack(spacing: 12) {
                Text("خلّصت \(set.name)").font(.system(size: 24, weight: .bold))
                Text("ربنا يتقبل").font(.system(size: 15)).foregroundStyle(Color.ink2)
                Button("من الأول") { model.records.restartDhikr(key) }.buttonStyle(IslandButtonStyle()).font(.system(size: 12, weight: .semibold))
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    private func go(_ i: Int) { chosen = i; showsHadith = false }

    private func count(_ i: Int) {
        let all = Readings.all[set], key = model.dhikrKey(set)
        model.say(set, i)
        // Leave the full ring up for a moment, then go to the next one still to be said.
        guard model.records.dhikrCount(key, i, model.today) >= all[i].times else { return }
        chosen = i
        Task {
            try? await Task.sleep(for: .milliseconds(450))
            if chosen == i { chosen = nil; showsHadith = false }
        }
    }
}
