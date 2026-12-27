import GeziraCore
import SwiftUI
import UniformTypeIdentifiers

struct IslandRoot: View {
    let model: AppModel
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        let mode = model.presentation
        let size = model.islandSize
        // Closed it must melt into the camera housing, so it is always black.
        let look = mode == .open ? model.prefs.look : .black
        let shape = NotchShape(flare: mode == .open ? AppModel.flare : 6, radius: mode == .open ? 34 : 11)

        ZStack(alignment: .top) {
            ZStack(alignment: .top) {
                switch mode {
                case .idle: Color.clear
                case .live: LiveRow(model: model).transition(.opacity)
                case .alert: AlertRow(model: model).transition(.opacity)
                case .open:
                    OpenIsland(model: model)
                        .frame(width: size.width, height: size.height)
                        .transition(.opacity.combined(with: .scale(scale: 0.95, anchor: .top)))
                }
            }
            .frame(width: size.width, height: size.height, alignment: .top)
            .padding(.horizontal, AppModel.flare)
            .background(LookBackground(look: look))
            .clipShape(shape)
            .contentShape(shape)
            .shadow(color: .black.opacity(mode == .open ? 0.3 : 0), radius: 14, y: 6)
            // The closed notch grows by a hair to hold the line, which keeps it readable on any wallpaper.
            // Behind the content: the line itself goes on top.
            .background {
                if model.prefs.horizon, mode != .open {
                    NotchShape(flare: 6, radius: 14).fill(.black).padding(EdgeInsets(top: 0, leading: -1, bottom: -3.2, trailing: -1))
                }
            }
            .overlay {
                // Open, the scene has the horizon.
                if model.prefs.horizon, mode != .open {
                    HorizonLine(horizon: model.horizon, radius: 11, isCalling: model.isCalling, marksIftar: model.fast?.phase == .fasting).transition(.opacity)
                }
            }
            .onDrop(of: [.fileURL], isTargeted: Bindable(model).isDropTargeted) { providers in
                model.tab = .files
                return FileDrop.load(providers) { model.add($0) }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .animation(reduceMotion ? .easeOut(duration: 0.15)
                   : mode == .open ? .spring(response: 0.4, dampingFraction: 0.8) : .spring(response: 0.34, dampingFraction: 0.95),
                   value: mode)
        .animation(reduceMotion || model.media == .youtube && model.tab == .media ? nil : .spring(response: 0.34, dampingFraction: 0.9), value: size)
        .environment(\.layoutDirection, .rightToLeft)
        .environment(\.locale, Locale(identifier: "ar_EG@numbers=latn"))
        .environment(\.colorScheme, look == .white ? .light : .dark)
        .foregroundStyle(Color.ink)
        .symbolRenderingMode(.monochrome)
        .ignoresSafeArea()
    }
}

enum FileDrop {
    static func load(_ providers: [NSItemProvider], _ done: @escaping @MainActor ([URL]) -> Void) -> Bool {
        Task { @MainActor in
            var urls: [URL] = []
            for p in providers {
                if let u = await withCheckedContinuation({ c in _ = p.loadObject(ofClass: URL.self) { u, _ in c.resume(returning: u) } }) { urls.append(u) }
            }
            done(urls)
        }
        return !providers.isEmpty
    }
}

// MARK: Closed states

private struct LiveRow: View {
    let model: AppModel
    var body: some View {
        let sky = model.sky
        HStack(spacing: 0) {
            Group {
                if model.radio.isOn {
                    Image(systemName: "dot.radiowaves.left.and.right").foregroundStyle(Color.ink)
                } else if model.music.isPlaying {
                    Artwork(image: model.music.artwork, side: 21, radius: 6)
                } else if let f = model.lastHourOfFast {
                    Image(systemName: f.phase.symbol).foregroundStyle(sky).accessibilityLabel(f.phase.title)
                } else if model.liveTime != nil {
                    Image(systemName: "timer").foregroundStyle(sky)
                } else {
                    Image(systemName: "airpods.pro").foregroundStyle(Color.ink)
                }
            }
            .padding(.leading, 12)
            Spacer()
            Group {
                if let t = model.liveTime {
                    Text(t.text).font(.ui(size: 13, weight: .semibold)).monospacedDigit()
                        .foregroundStyle(t.running ? sky : .ink2)
                } else if model.radio.isOn || model.music.isPlaying {
                    EqualizerBars(color: sky, moving: model.radio.state != .connecting).fixedSize()
                } else if let d = model.headphones.device {
                    if let b = d.battery {
                        ProgressRing(value: Double(b) / 100, color: b > 20 ? .good : .bad, width: 3).frame(width: 19, height: 19)
                    } else {
                        Image(systemName: "checkmark").foregroundStyle(Color.good)
                    }
                }
            }
            .padding(.trailing, 12)
        }
        .font(.ui(size: 13, weight: .semibold))
        .frame(height: model.notch.height)
    }
}

private struct AlertRow: View {
    let model: AppModel
    var body: some View {
        if let alert = model.alert {
            let color = alert.color ?? model.sky
            let side = (model.islandSize.width - model.notch.width) / 2
            HStack(spacing: 0) {
                HStack(spacing: 7) {
                    MovingSymbol(symbol: alert.symbol, motion: alert.motion).foregroundStyle(color)
                    Text(alert.title).lineLimit(1).truncationMode(.tail)
                }
                .padding(.leading, 14).frame(width: side, alignment: .leading)
                Spacer(minLength: 0)
                Group {
                    if let s = alert.detailSymbol { Image(systemName: s).foregroundStyle(color) }
                    else { Text(alert.detail).monospacedDigit().foregroundStyle(alert.color ?? .ink2) }
                }
                .lineLimit(1)
                .padding(.trailing, 14).frame(width: side, alignment: .trailing)
            }
            .font(.ui(size: 13, weight: .semibold))
            .frame(height: model.notch.height)
            .accessibilityElement(children: .combine)
        }
    }
}

/// The companion's icon with the motion chosen in settings.
struct MovingSymbol: View {
    let symbol: String
    let motion: Companion.Motion?
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        if let motion, !reduceMotion {
            Image(systemName: symbol).phaseAnimator([0, 1, 2, 3]) { view, p in
                switch motion {
                case .bounce: view.offset(y: p == 1 ? -4 : p == 3 ? -2 : 0)
                case .pulse: view.scaleEffect(p % 2 == 1 ? 1.18 : 1)
                case .shake: view.rotationEffect(.degrees(p == 1 ? 14 : p == 3 ? -14 : 0))
                case .heartbeat: view.scaleEffect(p == 1 ? 1.25 : p == 2 ? 1.05 : p == 3 ? 1.2 : 1)
                }
            } animation: { p in
                .easeInOut(duration: motion == .heartbeat && p == 0 ? 0.5 : motion == .shake ? 0.16 : 0.26)
            }
        } else {
            Image(systemName: symbol)
        }
    }
}

struct Artwork: View {
    let image: NSImage?
    let side: CGFloat
    let radius: CGFloat
    var body: some View {
        ZStack {
            Color.raised
            if let image {
                Image(nsImage: image).resizable().scaledToFill()
            } else {
                Image(systemName: "music.note").font(.ui(size: side * 0.4, weight: .medium)).foregroundStyle(Color.ink2)
            }
        }
        .frame(width: side, height: side)
        .clipShape(RoundedRectangle(cornerRadius: radius, style: .continuous))
        .accessibilityHidden(true)
    }
}

// MARK: Open

private struct OpenIsland: View {
    let model: AppModel
    var body: some View {
        ZStack(alignment: .top) {
            SkyScene(model: model)
            Group {
                switch model.tab {
                case .home: HomeView(model: model)
                case .prayer: PrayerPage(model: model)
                case .media: MediaView(model: model)
                case .focus: FocusView(model: model)
                case .calendar: Ground(model: model) { CalendarView(model: model) }
                case .camera: Ground(model: model) { CameraView(model: model) }
                case .games: Ground(model: model) { GamesView(model: model) }
                case .files, .clipboard: Ground(model: model) { FilesPage(model: model) }
                case .tools, .monitor: Ground(model: model) { ToolsPage(model: model) }
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            NavStrip(model: model)
        }
    }
}

/// The room under a raised horizon.
struct Ground<Content: View>: View {
    let model: AppModel
    @ViewBuilder let content: Content
    var body: some View {
        content
            .padding(EdgeInsets(top: model.scene.horizon + 12, leading: 26, bottom: 16, trailing: 26))
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}
