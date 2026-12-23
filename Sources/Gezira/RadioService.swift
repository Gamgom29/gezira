import AVFoundation
import Observation

struct Station: Identifiable, Equatable {
    let id: Int
    let name: String
    let flag: String
    let url: URL

    /// Live internet streams of the stations. None of this goes through Apple Music.
    static let all: [Station] = [
        ("إذاعة القرآن الكريم من القاهرة", "🇪🇬", "https://stream.radiojar.com/8s5u5tpdtwzuv"),
        ("إذاعة القرآن الكريم من مكة", "🇸🇦", "https://stream.radiojar.com/0tpy1h0kxtzuv"),
        ("إذاعة القرآن الكريم من الكويت", "🇰🇼", "https://radio.mp3islam.com/listen/quran_radio/radio.mp3"),
        ("إذاعة القرآن الكريم من الجزائر", "🇩🇿", "https://webradio1.tda.dz:8001/Coran_64K.mp3"),
        ("إذاعة القرآن الكريم من الشارقة", "🇦🇪", "https://l3.itworkscdn.net/smcquranlive/quranradiolive/icecast.audio"),
    ].enumerated().map { Station(id: $0.offset, name: $0.element.0, flag: $0.element.1, url: URL(string: $0.element.2)!) }
}

@MainActor @Observable
final class RadioService {
    enum State: Equatable { case stopped, connecting, playing, failed }

    private(set) var state: State = .stopped
    private(set) var station = Station.all[0]
    var volume: Double = 0.7 { didSet { player?.volume = Float(volume) } }
    var isOn: Bool { state == .playing || state == .connecting }

    @ObservationIgnored private var player: AVPlayer?
    @ObservationIgnored private var statusWatch: NSKeyValueObservation?
    @ObservationIgnored private var deadline: Task<Void, Never>?
    @ObservationIgnored private var retried = false
    @ObservationIgnored var willPlay: () -> Void = {}

    func select(_ s: Station, play: Bool) {
        station = s
        retried = false
        if play { start() } else { stop() }
    }

    func toggle() { if isOn { stop() } else { retried = false; start() } }

    func step(_ by: Int) {
        let n = Station.all.count
        select(Station.all[(station.id + by + n) % n], play: isOn)
    }

    func stop() { teardown(); state = .stopped }

    private func start() {
        teardown()
        willPlay()
        state = .connecting
        let p = AVPlayer(url: station.url)
        p.volume = Float(volume)
        player = p
        statusWatch = p.observe(\.timeControlStatus) { [weak self] p, _ in
            let playing = p.timeControlStatus == .playing
            Task { @MainActor in
                guard let self, self.player === p, self.isOn else { return }
                self.state = playing ? .playing : .connecting
                if playing { self.retried = false; self.deadline?.cancel(); self.deadline = nil } else { self.giveUpLater() }
            }
        }
        p.play()
        giveUpLater()
    }

    /// A dead stream never reports an error; it just stays silent.
    private func giveUpLater() {
        deadline?.cancel()
        deadline = Task { [weak self] in
            try? await Task.sleep(for: .seconds(9))
            guard let self, !Task.isCancelled, self.state == .connecting else { return }
            // Some stations answer only the second time.
            if !self.retried { self.retried = true; self.start(); return }
            self.teardown()
            self.state = .failed
        }
    }

    private func teardown() {
        deadline?.cancel(); deadline = nil
        statusWatch = nil
        player?.pause(); player = nil
    }

    func setPreview(_ s: State, station: Station) { state = s; self.station = station }
}
