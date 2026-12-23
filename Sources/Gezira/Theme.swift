import AppKit
import GeziraCore
import SwiftUI

extension Color {
    init(hex: UInt32) {
        self.init(.sRGB, red: Double(hex >> 16 & 255) / 255, green: Double(hex >> 8 & 255) / 255, blue: Double(hex & 255) / 255)
    }
    /// Picks by the island's own look, which the user sets independently of the system's.
    init(dark: UInt32, light: UInt32, darkAlpha: Double = 1, lightAlpha: Double = 1) {
        self.init(nsColor: NSColor(name: nil) { a in
            let isDark = a.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua
            return NSColor(Color(hex: isDark ? dark : light).opacity(isDark ? darkAlpha : lightAlpha))
        })
    }
    static let ink = Color(dark: 0xFFFFFF, light: 0x15161A)
    static let ink2 = Color(dark: 0xFFFFFF, light: 0x15161A, darkAlpha: 0.62, lightAlpha: 0.66)
    static let card = Color(dark: 0xFFFFFF, light: 0x15161A, darkAlpha: 0.075, lightAlpha: 0.05)
    static let raised = Color(dark: 0xFFFFFF, light: 0x15161A, darkAlpha: 0.12, lightAlpha: 0.09)
    static let track = Color(dark: 0xFFFFFF, light: 0x15161A, darkAlpha: 0.18, lightAlpha: 0.15)
    static let good = Color(dark: 0x5FD08A, light: 0x17804A)
    static let bad = Color(dark: 0xFF6B62, light: 0xC8322A)
    static let task = Color(dark: 0xFF8AA0, light: 0xC2304F)
    /// Text on top of a filled accent.
    static let onAccent = Color(dark: 0x000000, light: 0xFFFFFF)
}

extension Prayer {
    /// The island takes the colour of the sky at this part of the day.
    var sky: Color {
        switch self {
        case .fajr: Color(dark: 0x8FA8FF, light: 0x3A55C4)
        case .sunrise: Color(dark: 0x6CC8FF, light: 0x0F6FA8)
        case .dhuhr: Color(dark: 0xFFD466, light: 0x8A6100)
        case .asr: Color(dark: 0xFFB04D, light: 0x9A5700)
        case .maghrib: Color(dark: 0xFF8466, light: 0xB8401F)
        case .isha: Color(dark: 0xA996FF, light: 0x6446C8)
        }
    }
    var symbol: String {
        switch self {
        case .fajr: "sun.haze.fill"
        case .sunrise: "sunrise.fill"
        case .dhuhr: "sun.max.fill"
        case .asr: "sun.min.fill"
        case .maghrib: "sunset.fill"
        case .isha: "moon.stars.fill"
        }
    }
}

/// Black shape that hangs from the screen edge, with corners flaring outwards like the real notch.
struct NotchShape: Shape {
    var flare: CGFloat
    var radius: CGFloat

    var animatableData: AnimatablePair<CGFloat, CGFloat> {
        get { .init(flare, radius) }
        set { flare = newValue.first; radius = newValue.second }
    }

    func path(in r: CGRect) -> Path {
        let left = r.minX + AppModel.flare, right = r.maxX - AppModel.flare
        var p = Path()
        p.move(to: CGPoint(x: left - flare, y: r.minY))
        p.addQuadCurve(to: CGPoint(x: left, y: r.minY + flare), control: CGPoint(x: left, y: r.minY))
        p.addLine(to: CGPoint(x: left, y: r.maxY - radius))
        p.addQuadCurve(to: CGPoint(x: left + radius, y: r.maxY), control: CGPoint(x: left, y: r.maxY))
        p.addLine(to: CGPoint(x: right - radius, y: r.maxY))
        p.addQuadCurve(to: CGPoint(x: right, y: r.maxY - radius), control: CGPoint(x: right, y: r.maxY))
        p.addLine(to: CGPoint(x: right, y: r.minY + flare))
        p.addQuadCurve(to: CGPoint(x: right + flare, y: r.minY), control: CGPoint(x: right, y: r.minY))
        p.closeSubpath()
        return p
    }
}

struct IslandButtonStyle: ButtonStyle {
    var fill: Color = .raised
    var foreground: Color = .ink
    var padding: CGFloat = 12
    func makeBody(configuration: Configuration) -> some View { Content(configuration: configuration, style: self) }

    private struct Content: View {
        let configuration: Configuration
        let style: IslandButtonStyle
        @State private var hovering = false
        var body: some View {
            configuration.label
                .foregroundStyle(style.foreground)
                .padding(.horizontal, style.padding)
                .frame(height: 28)
                .background(style.fill, in: Capsule())
                .opacity(hovering ? 0.85 : 1)
                .opacity(configuration.isPressed ? 0.6 : 1)
                .contentShape(Capsule())
                .onHover { hovering = $0 }
        }
    }
}

struct IconButton: View {
    let symbol: String
    let label: String
    var size: CGFloat = 13
    var frame: CGFloat = 28
    let action: () -> Void
    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            Image(systemName: symbol)
                .font(.system(size: size, weight: .semibold))
                .frame(width: frame, height: frame)
                .background(hovering ? Color.raised : .clear, in: Circle())
                .contentShape(Circle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .help(label)
        .accessibilityLabel(label)
    }
}

/// Animated by Core Animation, so it costs the app no redraws while music plays.
struct EqualizerBars: NSViewRepresentable {
    let color: Color
    let moving: Bool

    func makeNSView(context: Context) -> BarsView { BarsView() }
    func updateNSView(_ view: BarsView, context: Context) { view.update(color: NSColor(color), moving: moving) }

    final class BarsView: NSView {
        private let bars = (0..<4).map { _ in CALayer() }
        private var moving = false
        private static let heights: [[Double]] = [[0.3, 0.8, 0.45, 1, 0.3], [0.9, 0.4, 1, 0.55, 0.9],
                                                  [0.5, 1, 0.35, 0.75, 0.5], [0.35, 0.6, 0.9, 0.3, 0.35]]

        init() {
            super.init(frame: NSRect(x: 0, y: 0, width: 17, height: 14))
            wantsLayer = true
            for (i, bar) in bars.enumerated() {
                bar.frame = CGRect(x: CGFloat(i) * 4.6, y: 0, width: 2.8, height: 14)
                bar.cornerRadius = 1.4
                bar.transform = CATransform3DMakeScale(1, [0.45, 0.9, 0.6, 0.35][i], 1)
                layer?.addSublayer(bar)
            }
        }
        required init?(coder: NSCoder) { fatalError() }
        override var intrinsicContentSize: NSSize { NSSize(width: 17, height: 14) }

        func update(color: NSColor, moving: Bool) {
            effectiveAppearance.performAsCurrentDrawingAppearance { bars.forEach { $0.backgroundColor = color.cgColor } }
            self.moving = moving && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
            animate()
        }
        override func viewDidMoveToWindow() { super.viewDidMoveToWindow(); animate() }

        private func animate() {
            guard moving, window != nil else { bars.forEach { $0.removeAllAnimations() }; return }
            for (i, bar) in bars.enumerated() where bar.animation(forKey: "eq") == nil {
                let a = CAKeyframeAnimation(keyPath: "transform.scale.y")
                // Real NSNumbers: a literal bridged straight to [Any] crashed Core Animation in optimized builds.
                a.values = Self.heights[i].map { NSNumber(value: $0) }
                a.duration = [1.1, 0.95, 1.25, 1.05][i]
                a.repeatCount = .infinity
                a.isRemovedOnCompletion = false
                bar.add(a, forKey: "eq")
            }
        }
    }
}

/// Blurs whatever is behind the island, for the glass look.
struct GlassBackground: NSViewRepresentable {
    func makeNSView(context: Context) -> NSVisualEffectView {
        let v = NSVisualEffectView()
        v.material = .hudWindow
        v.blendingMode = .behindWindow
        v.state = .active
        v.appearance = NSAppearance(named: .darkAqua)
        return v
    }
    func updateNSView(_ v: NSVisualEffectView, context: Context) {}
}

struct LookBackground: View {
    let look: Look
    var body: some View {
        switch look {
        case .black: Color.black
        case .white: Color(hex: 0xF7F7F9)
        case .glass: ZStack { GlassBackground(); Color.black.opacity(0.35) }
        }
    }
}

struct Card<Content: View>: View {
    var padding: CGFloat = 12
    @ViewBuilder let content: Content
    var body: some View {
        content
            .padding(padding)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
            .background(Color.card, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
    }
}

struct CardTitle: View {
    let text: String
    let symbol: String
    init(_ text: String, _ symbol: String) { self.text = text; self.symbol = symbol }
    var body: some View {
        Label(text, systemImage: symbol).font(.system(size: 12, weight: .medium)).foregroundStyle(Color.ink2).lineLimit(1)
    }
}

/// Segments in the island. System segmented controls look disabled in a window that never becomes active.
struct Segments<T: Hashable>: View {
    let items: [T]
    @Binding var selection: T
    let title: (T) -> String
    var symbol: (T) -> String? = { _ in nil }
    var body: some View {
        HStack(spacing: 5) {
            ForEach(items, id: \.self) { item in
                let on = item == selection
                Button { selection = item } label: {
                    HStack(spacing: 5) {
                        if let s = symbol(item) { Image(systemName: s) }
                        Text(title(item))
                    }
                    .font(.system(size: 12, weight: .semibold))
                }
                .buttonStyle(IslandButtonStyle(fill: on ? .ink : .raised, foreground: on ? .onAccent : .ink))
                .accessibilityAddTraits(on ? .isSelected : [])
            }
        }
    }
}

struct ProgressRing: View {
    let value: Double
    let color: Color
    var width: CGFloat = 6
    var body: some View {
        ZStack {
            Circle().stroke(color.opacity(0.2), lineWidth: width)
            Circle().trim(from: 0, to: min(1, max(0, value)))
                .stroke(color, style: StrokeStyle(lineWidth: width, lineCap: .round))
                .rotationEffect(.degrees(-90))
        }
        .padding(width / 2)
        .environment(\.layoutDirection, .leftToRight)
        .animation(.easeOut(duration: 0.25), value: value)
    }
}

/// A smooth line through values between 0 and 1, never overshooting them.
struct TrendLine: Shape {
    let values: [Double]
    var closed = false
    var top: Double = 1
    func path(in r: CGRect) -> Path {
        guard values.count > 1 else { return Path() }
        let pts = values.enumerated().map { i, v in
            CGPoint(x: r.minX + r.width * CGFloat(i) / CGFloat(values.count - 1), y: r.maxY - r.height * CGFloat(min(1, max(0, v / max(top, 0.0001)))))
        }
        var p = Path()
        p.move(to: pts[0])
        for (a, b) in zip(pts, pts.dropFirst()) {
            let m = (a.x + b.x) / 2
            p.addCurve(to: b, control1: CGPoint(x: m, y: a.y), control2: CGPoint(x: m, y: b.y))
        }
        if closed {
            p.addLine(to: CGPoint(x: r.maxX, y: r.maxY)); p.addLine(to: CGPoint(x: r.minX, y: r.maxY)); p.closeSubpath()
        }
        return p
    }
}

/// Last seven days in the style chosen in settings. Oldest on the left, today on the right.
struct WeekChart: View {
    let values: [Double]
    let days: [String]
    let style: ChartStyle
    let color: Color

    private static let letters = ["ح", "ن", "ث", "ر", "خ", "ج", "س"]

    var body: some View {
        VStack(spacing: 2) {
            switch style {
            case .line:
                ZStack {
                    TrendLine(values: values, closed: true).fill(LinearGradient(colors: [color.opacity(0.4), color.opacity(0)], startPoint: .top, endPoint: .bottom))
                    TrendLine(values: values).stroke(color, style: StrokeStyle(lineWidth: 1.8, lineCap: .round))
                }
                .padding(.vertical, 2).padding(.horizontal, 5)
            case .rings:
                HStack(spacing: 2) {
                    ForEach(values.indices, id: \.self) { ProgressRing(value: values[$0], color: color, width: 2.5).frame(maxWidth: .infinity) }
                }
            case .bars:
                HStack(spacing: 3) {
                    ForEach(values.indices, id: \.self) { i in
                        GeometryReader { g in
                            RoundedRectangle(cornerRadius: 2).fill(color.opacity(0.18))
                            RoundedRectangle(cornerRadius: 2).fill(color)
                                .frame(height: max(2, g.size.height * values[i])).frame(maxHeight: .infinity, alignment: .bottom)
                        }
                        .padding(.horizontal, 1.5)
                    }
                }
            }
            HStack(spacing: 0) {
                ForEach(days.indices, id: \.self) { i in
                    let weekday = DayKey.date(days[i]).map { DayKey.calendar.component(.weekday, from: $0) } ?? 1
                    Text(Self.letters[weekday - 1])
                        .font(.system(size: 9, weight: i == days.count - 1 ? .bold : .regular))
                        .foregroundStyle(i == days.count - 1 ? Color.ink : .ink2)
                        .frame(maxWidth: .infinity)
                }
            }
        }
        .environment(\.layoutDirection, .leftToRight)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("آخر سبع أيام")
        .accessibilityValue(values.map { "\(Int($0 * 100))%" }.joined(separator: "، "))
    }
}
