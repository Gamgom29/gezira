import AppKit
import GeziraCore
import SwiftUI
import WebKit

struct MediaView: View {
    let model: AppModel
    var body: some View {
        switch model.media {
        case .music: MusicPage(model: model, music: model.music)
        case .radio: RadioPage(model: model, radio: model.radio)
        case .youtube:
            VStack(spacing: 10) {
                MediaSwitch(model: model)
                YouTubePage(model: model, youtube: model.youtube)
            }
            .padding(EdgeInsets(top: model.scene.horizon + 10, leading: 26, bottom: 16, trailing: 26))
        }
    }
}

private struct MediaSwitch: View {
    let model: AppModel
    var body: some View { Segments(items: MediaPage.allCases, selection: Bindable(model).media, title: \.title).fixedSize() }
}

struct SliderBar: View {
    /// 0...1
    let value: Double
    var color: Color = .ink
    var height: CGFloat = 4
    var live = false
    let label: String
    let set: (Double) -> Void
    @State private var dragging: Double?

    var body: some View {
        GeometryReader { geo in
            let v = min(1, max(0, dragging ?? value))
            ZStack(alignment: .leading) {
                Capsule().fill(Color.track)
                Capsule().fill(color).frame(width: max(height, geo.size.width * v))
            }
            .frame(height: height).frame(maxHeight: .infinity)
            .contentShape(Rectangle())
            .gesture(DragGesture(minimumDistance: 0)
                .onChanged { let d = min(1, max(0, $0.location.x / geo.size.width)); dragging = d; if live { set(d) } }
                .onEnded { _ in if let d = dragging, !live { set(d) }; dragging = nil })
        }
        .frame(height: 14)
        // Sound and time run left to right in every language.
        .environment(\.layoutDirection, .leftToRight)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(label)
        .accessibilityValue("\(Int(value * 100))%")
        .accessibilityAdjustableAction { set(min(1, max(0, value + ($0 == .increment ? 0.05 : -0.05)))) }
    }
}

private struct Transport: View {
    let playing: Bool
    var stops = false
    var big: CGFloat = 40
    let previous: () -> Void, toggle: () -> Void, next: () -> Void
    var body: some View {
        HStack(spacing: big * 0.45) {
            IconButton(symbol: "backward.end.fill", label: "السابق", size: big * 0.36, frame: big * 0.75, action: previous)
            Button(action: toggle) {
                Image(systemName: playing ? (stops ? "stop.fill" : "pause.fill") : "play.fill").font(.system(size: big * 0.42, weight: .bold))
                    .foregroundStyle(Color.onAccent).frame(width: big, height: big).background(Color.ink, in: Circle()).contentShape(Circle())
            }
            .buttonStyle(.plain).accessibilityLabel(playing ? "إيقاف" : "تشغيل")
            IconButton(symbol: "forward.end.fill", label: "التالي", size: big * 0.36, frame: big * 0.75, action: next)
        }
        .environment(\.layoutDirection, .leftToRight)
    }
}

// MARK: Music

/// The radio when it is on, otherwise the current song, in the row at the bottom of the day.
struct NowPlaying: View {
    let model: AppModel
    var body: some View {
        if model.radio.isOn {
            row(model.radio.station.name, true, stops: true, toggle: model.radio.toggle) { StationArt(station: model.radio.station, side: 28, sky: model.sky) }
        } else if let t = model.music.track {
            row(t.title, t.isPlaying, toggle: model.music.playPause) { Artwork(image: model.music.artwork, side: 28, radius: 7) }
        }
    }

    private func row(_ title: String, _ playing: Bool, stops: Bool = false, toggle: @escaping () -> Void, @ViewBuilder art: () -> some View) -> some View {
        HStack(spacing: 7) {
            Button { model.media = model.radio.isOn ? .radio : .music; model.tab = .media } label: {
                HStack(spacing: 7) { art(); Text(title).font(.system(size: 12.5, weight: .semibold)).lineLimit(1).frame(maxWidth: 110, alignment: .leading) }.contentShape(Rectangle())
            }
            .buttonStyle(.plain).help(title)
            IconButton(symbol: playing ? (stops ? "stop.fill" : "pause.fill") : "play.fill", label: playing ? "إيقاف" : "تشغيل", size: 12, frame: 26, action: toggle)
        }
        .fixedSize()
    }
}

/// The song is the day: the sun is where it has got to.
private struct MusicPage: View {
    let model: AppModel
    let music: MusicService

    var body: some View {
        let line = model.scene.horizon
        ZStack(alignment: .top) {
            HStack(alignment: .top, spacing: 16) {
                if let t = music.track {
                    Button(action: music.openPlayer) { Artwork(image: music.artwork, side: 104, radius: 16) }.buttonStyle(.plain).help("افتح \(t.player.name)").accessibilityLabel("افتح \(t.player.name)")
                    Hero(title: t.title, detail: t.artist, size: 28).padding(.top, 8)
                } else {
                    let denied = music.permissionDenied
                    VStack(alignment: .leading, spacing: 10) {
                        Hero(title: denied ? "محتاج إذنك" : "مفيش حاجة شغالة", detail: denied ? "اسمح لجزيرة تتحكم في المشغّل" : "شغّل حاجة على Music أو Spotify", size: 28)
                        Button(denied ? "افتح إعدادات الأتمتة" : "افتح المشغّل") {
                            if denied { NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Automation")!) } else { music.openPlayer() }
                        }
                        .buttonStyle(IslandButtonStyle()).font(.system(size: 12.5, weight: .semibold))
                    }
                }
                Spacer()
                MediaSwitch(model: model)
            }
            .padding(.horizontal, 30).padding(.top, model.notch.height + 14)

            if let t = music.track {
                let position = model.scrub.map { $0 * t.duration } ?? t.position(at: model.now)
                if t.duration > 0 {
                    LineScrubber(model: model, value: position / t.duration, label: "مكان التشغيل") { music.seek(to: $0 * t.duration) }.padding(.top, line - 17)
                    HStack {
                        Text(verbatim: Countdown.format(position.rounded(.down)))
                        Spacer()
                        Text(verbatim: "-" + Countdown.format(t.duration - position))
                    }
                    .font(.system(size: 12, weight: .medium)).monospacedDigit().foregroundStyle(Color.ink2)
                    .environment(\.layoutDirection, .leftToRight).padding(.horizontal, SceneLayout.margin).padding(.top, line + 10).allowsHitTesting(false)
                }
                HStack(alignment: .top, spacing: 30) {
                    lyrics(position).frame(maxWidth: .infinity)
                    VStack(spacing: 12) {
                        Transport(playing: t.isPlaying, big: 46, previous: music.previousTrack, toggle: music.playPause, next: music.nextTrack)
                        Volume(value: Double(t.volume) / 100, label: "صوت المشغّل") { music.setVolume(Int($0 * 100)) }
                    }
                    .frame(width: 230)
                    upNext(t).frame(maxWidth: .infinity)
                }
                .frame(height: 100).padding(.horizontal, 34).padding(.top, line + 34)
            }
        }
    }

    @ViewBuilder private func lyrics(_ position: TimeInterval) -> some View {
        if music.lyrics.isEmpty {
            Text("مفيش كلمات متزامنة للمقطع ده").font(.system(size: 12.5)).foregroundStyle(Color.ink2).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        } else {
            let current = Lyrics.index(in: music.lyrics, at: position)
            ScrollViewReader { proxy in
                ScrollView(showsIndicators: false) {
                    VStack(alignment: .leading, spacing: 8) {
                        ForEach(music.lyrics.indices, id: \.self) { i in
                            Button { music.seek(to: music.lyrics[i].time) } label: {
                                Text(music.lyrics[i].text).font(.system(size: i == current ? 17 : 13, weight: i == current ? .bold : .medium))
                                    .foregroundStyle(i == current ? model.sky : .ink2).frame(maxWidth: .infinity, alignment: .leading).contentShape(Rectangle())
                            }
                            .buttonStyle(.plain).id(i)
                        }
                    }
                }
                .mask(LinearGradient(stops: [.init(color: .clear, location: 0), .init(color: .black, location: 0.18), .init(color: .black, location: 0.82), .init(color: .clear, location: 1)], startPoint: .top, endPoint: .bottom))
                .onAppear { if let current { proxy.scrollTo(current, anchor: .center) } }
                .onChange(of: current) { _, i in if let i { withAnimation(.easeOut(duration: 0.3)) { proxy.scrollTo(i, anchor: .center) } } }
            }
        }
    }

    private func upNext(_ t: MusicService.Track) -> some View {
        VStack(alignment: .leading, spacing: 7) {
            Text("اللي جاي").font(.system(size: 12.5, weight: .bold))
            if music.upNext.isEmpty {
                Text(t.player == .spotify ? "Spotify مش بيشارك قايمة اللي جاي" : "مفيش حاجة بعدها").font(.system(size: 12.5)).foregroundStyle(Color.ink2)
            }
            ForEach(music.upNext.prefix(4).indices, id: \.self) { Text(music.upNext[$0]).font(.system(size: 12.5, weight: .medium)).foregroundStyle(Color.ink2).lineLimit(1) }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
}

private struct Volume: View {
    let value: Double
    var live = false
    let label: String
    let set: (Double) -> Void
    var body: some View {
        HStack(spacing: 9) {
            Image(systemName: "speaker.fill")
            SliderBar(value: value, live: live, label: label, set: set)
            Image(systemName: "speaker.wave.3.fill")
        }
        .font(.system(size: 11)).foregroundStyle(Color.ink2).environment(\.layoutDirection, .leftToRight)
    }
}

// MARK: Radio

private struct StationArt: View {
    let station: Station
    let side: CGFloat
    let sky: Color
    var body: some View {
        RoundedRectangle(cornerRadius: side * 0.24, style: .continuous)
            .fill(LinearGradient(colors: [Color(hex: 0x2B2A66), Color(hex: 0x5A4FB0)], startPoint: .top, endPoint: .bottom))
            .overlay { Image(systemName: "book.closed.fill").font(.system(size: side * 0.4)).foregroundStyle(.white) }
            .overlay(alignment: .bottomTrailing) { Text(station.flag).font(.system(size: side * 0.24)).padding(side * 0.07) }
            .frame(width: side, height: side).accessibilityHidden(true)
    }
}

private struct RadioStatus: View {
    let state: RadioService.State
    var body: some View {
        switch state {
        case .playing: HStack(spacing: 6) { Circle().fill(Color.bad).frame(width: 8, height: 8); Text("مباشر") }
        case .connecting: Text("بيوصّل…").foregroundStyle(Color.ink2)
        case .failed: Text("المحطة مش بترد دلوقتي").foregroundStyle(Color.bad)
        case .stopped: Text("اضغط تشغيل").foregroundStyle(Color.ink2)
        }
    }
}

private struct RadioPage: View {
    let model: AppModel
    let radio: RadioService
    var body: some View {
        let line = model.scene.horizon
        ZStack(alignment: .top) {
            HStack(alignment: .top, spacing: 16) {
                StationArt(station: radio.station, side: 84, sky: model.sky)
                VStack(alignment: .leading, spacing: 4) {
                    Text(radio.station.name).font(.system(size: 28, weight: .bold)).lineLimit(1).minimumScaleFactor(0.6)
                    RadioStatus(state: radio.state).font(.system(size: 15, weight: .medium))
                }
                .padding(.top, 8)
                Spacer()
                MediaSwitch(model: model)
            }
            .padding(.horizontal, 30).padding(.top, model.notch.height + 14)

            HStack(spacing: 34) {
                LazyVGrid(columns: [GridItem(.flexible(), spacing: 14), GridItem(.flexible())], spacing: 4) { ForEach(Station.all) { station($0) } }.frame(maxWidth: .infinity)
                VStack(spacing: 14) {
                    Transport(playing: radio.isOn, stops: true, big: 46, previous: { radio.step(-1) }, toggle: radio.toggle, next: { radio.step(1) })
                    Volume(value: radio.volume, live: true, label: "صوت الإذاعة") { radio.volume = $0; model.prefs.radioVolume = $0 }
                }
                .frame(width: 230)
            }
            .frame(height: 112).padding(.horizontal, 26).padding(.top, line + 18)
        }
    }

    private func station(_ s: Station) -> some View {
        let on = s == radio.station
        return Button { radio.select(s, play: true); model.prefs.station = s.id } label: {
            HStack(spacing: 9) {
                Text(s.flag)
                Text(s.name).font(.system(size: 13, weight: on ? .bold : .medium)).foregroundStyle(on ? model.sky : .ink).lineLimit(1)
                Spacer()
                if on, radio.isOn { EqualizerBars(color: model.sky, moving: radio.state == .playing).fixedSize() }
            }
            .padding(.horizontal, 8).frame(height: 32)
            .background(on ? Color.raised : .clear, in: Capsule()).contentShape(Rectangle())
        }
        .buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
    }
}

// MARK: YouTube

private struct YouTubePage: View {
    let model: AppModel
    let youtube: YouTubeService
    @State private var query = ""
    @State private var startSize: CGSize?

    var body: some View {
        VStack(spacing: 8) {
            HStack(spacing: 6) {
                if youtube.isBrowsing {
                    IconButton(symbol: "chevron.right", label: "رجوع", action: youtube.back).disabled(!youtube.canGoBack).opacity(youtube.canGoBack ? 1 : 0.35)
                    IconButton(symbol: "house.fill", label: "الفيديوهات") { youtube.goHome(); model.isPinned = false }
                }
                TextField("دوّر في يوتيوب أو حط لينك الفيديو واضغط Enter", text: $query)
                    .textFieldStyle(.plain).font(.system(size: 12.5)).padding(.horizontal, 12).frame(height: 28)
                    .background(Color.raised, in: Capsule())
                    .onSubmit { if !query.isEmpty { youtube.submit(query); model.isPinned = true; query = "" } }
                IconButton(symbol: "safari", label: "افتح في المتصفح", action: youtube.openInBrowser)
            }
            Group { if youtube.isBrowsing { WebPage(web: youtube.web) } else { feed } }
                .clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
        }
        .overlay(alignment: .bottomLeading) { grip(-1) }
        .overlay(alignment: .bottomTrailing) { grip(1) }
    }

    private var feed: some View {
        let topics = model.prefs.channels.map(\.topic).reduce(into: [String]()) { if !$0.contains($1) { $0.append($1) } }
        let shown = youtube.videos.filter { youtube.topic == nil || $0.topic == youtube.topic }
        return VStack(alignment: .leading, spacing: 9) {
            HStack(spacing: 5) {
                Segments(items: [nil] + topics.map(Optional.some), selection: Bindable(youtube).topic, title: { $0 ?? "الكل" })
                Spacer()
                IconButton(symbol: "arrow.clockwise", label: "حدّث") { youtube.loadHome(model.prefs.channels, force: true) }
                IconButton(symbol: "plus", label: "ضيف قناة") { model.openSettings(.youtube) }
            }
            if shown.isEmpty {
                Text(youtube.isLoading ? "بيجيب الفيديوهات…" : youtube.loadFailed ? "مقدرتش أوصل ليوتيوب. اتأكد من النت وحدّث." : "مفيش فيديوهات هنا. ضيف قناة من علامة +.")
                    .font(.system(size: 13)).foregroundStyle(Color.ink2).frame(maxWidth: .infinity, maxHeight: .infinity)
            } else {
                ScrollView(showsIndicators: false) {
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 160), spacing: 10, alignment: .top)], spacing: 14) {
                        ForEach(shown.prefix(60), id: \.video.id) { VideoTile(video: $0.video) { model.watch($0) } }
                    }
                }
            }
        }
    }

    /// Drag either bottom corner to resize. The island stays centred, so each side moves by the same amount.
    private func grip(_ direction: CGFloat) -> some View {
        Image(systemName: direction > 0 ? "arrow.down.left" : "arrow.down.right").font(.system(size: 10, weight: .bold)).foregroundStyle(Color.ink)
            .frame(width: 24, height: 24).background(LookBackground(look: .black).opacity(0.001)).background(Color.raised, in: Circle()).contentShape(Circle())
            .offset(x: 0, y: 10)
            .gesture(DragGesture(minimumDistance: 1, coordinateSpace: .global)
                .onChanged { g in
                    let s = startSize ?? model.openSize
                    startSize = s
                    // Leading is the right side here, so its handle grows the island by moving right.
                    model.prefs.youtubeWidth = min(model.screen.width - 80, max(1040, s.width - direction * g.translation.width * 2))
                    model.prefs.youtubeHeight = min(model.screen.height - 150, max(400, s.height + g.translation.height))
                }
                .onEnded { _ in startSize = nil })
            .accessibilityLabel("غيّر الحجم")
    }
}

private struct VideoTile: View {
    let video: YouTubeVideo
    let open: (URL) -> Void
    @State private var hovering = false
    var body: some View {
        Button { open(video.watch) } label: {
            VStack(alignment: .leading, spacing: 5) {
                Color.raised.aspectRatio(16 / 9, contentMode: .fit)
                    .overlay { AsyncImage(url: video.thumbnail) { $0.resizable().scaledToFill() } placeholder: { Color.clear } }
                    .overlay { if hovering { Image(systemName: "play.circle.fill").font(.system(size: 30)).foregroundStyle(.white, .black.opacity(0.6)).symbolRenderingMode(.palette) } }
                    .clipShape(RoundedRectangle(cornerRadius: 9, style: .continuous))
                Text(video.title).font(.system(size: 12, weight: .semibold)).lineLimit(2).multilineTextAlignment(.leading)
                Text(video.channel).font(.system(size: 10.5)).foregroundStyle(Color.ink2).lineLimit(1)
            }
            .frame(maxWidth: .infinity, alignment: .leading).contentShape(Rectangle())
        }
        .buttonStyle(.plain).onHover { hovering = $0 }
    }
}

/// Hosts the one shared web view, so a video survives switching tabs.
private struct WebPage: NSViewRepresentable {
    let web: WKWebView
    func makeNSView(context: Context) -> NSView { let v = NSView(); attach(v); return v }
    func updateNSView(_ v: NSView, context: Context) { if web.superview !== v { attach(v) } }
    private func attach(_ v: NSView) {
        web.removeFromSuperview()
        web.frame = v.bounds
        web.autoresizingMask = [.width, .height]
        v.addSubview(web)
    }
}
