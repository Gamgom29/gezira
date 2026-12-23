import GeziraCore
import SwiftUI

/// The bottom edge of the island, from its right side to its left, `out` points outside it.
/// The day runs right to left like the text.
private struct HorizonEdge: Shape {
    var radius: CGFloat
    var out: CGFloat

    var animatableData: AnimatablePair<CGFloat, CGFloat> {
        get { .init(radius, out) }
        set { radius = newValue.first; out = newValue.second }
    }

    func path(in rect: CGRect) -> Path {
        let r = rect.insetBy(dx: AppModel.flare - out, dy: 0), y = rect.maxY + out, c = radius + out
        var p = Path()
        p.move(to: CGPoint(x: r.maxX, y: y - c))
        p.addQuadCurve(to: CGPoint(x: r.maxX - c, y: y), control: CGPoint(x: r.maxX, y: y))
        p.addLine(to: CGPoint(x: r.minX + c, y: y))
        p.addQuadCurve(to: CGPoint(x: r.minX, y: y - c), control: CGPoint(x: r.minX, y: y))
        return p
    }
}

/// Sun or crescent hanging from the edge: the higher the real one is, the further it comes out.
private struct HorizonBody: Shape {
    var progress: Double
    var altitude: Double
    var size: CGFloat
    var radius: CGFloat
    /// How far it hangs at the highest point. The open island has the tab bar right below it.
    let drop: CGFloat
    let isMoon: Bool

    var animatableData: AnimatablePair<AnimatablePair<Double, Double>, AnimatablePair<CGFloat, CGFloat>> {
        get { .init(.init(progress, altitude), .init(size, radius)) }
        set { progress = newValue.first.first; altitude = newValue.first.second; size = newValue.second.first; radius = newValue.second.second }
    }

    func path(in r: CGRect) -> Path {
        // Kept off the rounded corners.
        let left = r.minX + AppModel.flare + radius, right = r.maxX - AppModel.flare - radius
        let center = CGPoint(x: right - (right - left) * progress, y: r.maxY + 1 + drop * altitude)
        let disc = Path(ellipseIn: CGRect(x: center.x - size / 2, y: center.y - size / 2, width: size, height: size))
        guard isMoon else { return disc }
        return disc.subtracting(Path(ellipseIn: CGRect(x: center.x - size * 0.72, y: center.y - size * 0.58, width: size * 0.86, height: size * 0.86)))
    }
}

/// Everything to the right of the sun: the part of the day that has passed.
private struct Passed: Shape {
    var progress: Double
    var radius: CGFloat
    var animatableData: AnimatablePair<Double, CGFloat> {
        get { .init(progress, radius) }
        set { progress = newValue.first; radius = newValue.second }
    }
    func path(in r: CGRect) -> Path {
        let left = r.minX + AppModel.flare + radius, right = r.maxX - AppModel.flare - radius
        let x = right - (right - left) * progress
        return Path(CGRect(x: x, y: r.minY - 10, width: r.maxX + 10 - x, height: r.height + 30))
    }
}

/// The island's signature: a thin line of sky under the notch with the sun where it really is.
struct HorizonLine: View {
    let horizon: Horizon
    let radius: CGFloat
    let isOpen: Bool
    let isCalling: Bool
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        let width: CGFloat = isOpen ? 2.5 : 2
        let edge = HorizonEdge(radius: radius, out: width / 2)
        let sun = HorizonBody(progress: horizon.progress, altitude: horizon.altitude, size: isOpen ? 11 : 9, radius: radius, drop: isOpen ? 0 : 3.5, isMoon: horizon.isNight)
        let sky = LinearGradient(stops: horizon.marks.map { .init(color: $0.prayer.sky, location: 1 - $0.at) }.reversed(), startPoint: .leading, endPoint: .trailing)
        let now = (horizon.marks.last { $0.at <= horizon.progress } ?? horizon.marks[0]).prayer.sky
        let style = StrokeStyle(lineWidth: width, lineCap: .round)

        ZStack {
            if isCalling { Glow(edge: edge, sky: sky, moving: !reduceMotion).transition(.opacity) }
            Group {
                edge.stroke(sky, style: style).opacity(isCalling ? 1 : 0.32)
                edge.stroke(sky, style: style).clipShape(Passed(progress: horizon.progress, radius: radius))
            }
            .mask(LinearGradient(stops: fade, startPoint: .leading, endPoint: .trailing).padding(-10))
            if !isOpen { HorizonBody(progress: horizon.progress, altitude: horizon.altitude, size: 12, radius: radius, drop: 3.5, isMoon: false).fill(.black) }
            sun.fill(now).brightness(0.08).shadow(color: now.opacity(0.9), radius: isOpen ? 7 : 3.5)
        }
        .animation(.easeInOut(duration: 1), value: isCalling)
        .environment(\.layoutDirection, .leftToRight)
        // The sun keeps its real colour on the white island too.
        .environment(\.colorScheme, .dark)
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }

    /// The line dissolves into the corners instead of ending abruptly.
    private var fade: [Gradient.Stop] {
        let e = isOpen ? 0.05 : 0.17
        return [.init(color: .clear, location: isOpen ? 0.02 : 0.08), .init(color: .black, location: e), .init(color: .black, location: 1 - e), .init(color: .clear, location: isOpen ? 0.98 : 0.92)]
    }

    private struct Glow: View {
        let edge: HorizonEdge
        let sky: LinearGradient
        let moving: Bool
        @State private var bright = false
        var body: some View {
            ZStack {
                edge.stroke(sky, style: StrokeStyle(lineWidth: 12, lineCap: .round)).blur(radius: 9)
                edge.stroke(sky, style: StrokeStyle(lineWidth: 5, lineCap: .round)).blur(radius: 2.5)
            }
            .opacity(bright || !moving ? 1 : 0.35)
            .onAppear { if moving { withAnimation(.easeInOut(duration: 1.6).repeatForever(autoreverses: true)) { bright = true } } }
        }
    }
}
