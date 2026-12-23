import AppKit
import GeziraCore
import Observation

/// Reads and controls Spotify and Apple Music. Track changes arrive as system broadcasts;
/// details and controls go through AppleScript, which macOS asks the user to allow once per player.
@MainActor @Observable
final class MusicService {
    enum Player: String, CaseIterable {
        case spotify = "com.spotify.client"
        case music = "com.apple.Music"

        var notification: Notification.Name {
            .init(self == .spotify ? "com.spotify.client.PlaybackStateChanged" : "com.apple.Music.playerInfo")
        }
        var name: String { self == .spotify ? "Spotify" : "Music" }
        var isRunning: Bool { !NSRunningApplication.runningApplications(withBundleIdentifier: rawValue).isEmpty }
    }

    struct Track: Equatable {
        var player: Player
        var id: String
        var title: String
        var artist: String
        var duration: TimeInterval
        var position: TimeInterval
        var isPlaying: Bool
        var updated: Date
        var volume = 50

        func position(at now: Date) -> TimeInterval {
            let p = isPlaying ? position + now.timeIntervalSince(updated) : position
            return duration > 0 ? min(max(0, p), duration) : max(0, p)
        }
    }

    var track: Track?
    var artwork: NSImage?
    private(set) var lyrics: [LyricLine] = []
    private(set) var upNext: [String] = []
    private(set) var permissionDenied = false
    var isPlaying: Bool { track?.isPlaying ?? false }

    @ObservationIgnored var onPlaying: () -> Void = {}
    @ObservationIgnored private var observers: [NSObjectProtocol] = []
    @ObservationIgnored private var refreshTask: Task<Void, Never>?

    func start() {
        for player in Player.allCases {
            observers.append(DistributedNotificationCenter.default().addObserver(
                forName: player.notification, object: nil, queue: .main) { [weak self] _ in
                    MainActor.assumeIsolated { self?.refresh(preferring: player) }
                })
        }
        observers.append(NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didTerminateApplicationNotification, object: nil, queue: .main) { [weak self] note in
                let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
                let id = app?.bundleIdentifier
                MainActor.assumeIsolated {
                    if let self, self.track?.player.rawValue == id { self.track = nil; self.artwork = nil }
                }
            })
        refresh()
    }

    func refresh(preferring preferred: Player? = nil) {
        refreshTask?.cancel()
        refreshTask = Task { [weak self] in
            // Players broadcast several times per change; act on the last one.
            try? await Task.sleep(for: .milliseconds(120))
            guard !Task.isCancelled, let self else { return }
            var found: [Track] = []
            for player in Player.allCases where player.isRunning {
                if let t = await self.fetch(player) { found.append(t) }
                if Task.isCancelled { return }
            }
            let current = preferred ?? self.track?.player
            let new = found.first { $0.isPlaying && $0.player == current }
                ?? found.first { $0.isPlaying }
                ?? found.first { $0.player == current }
                ?? found.first
            let changed = new?.id != self.track?.id
            if new?.isPlaying == true, self.track?.isPlaying != true { self.onPlaying() }
            self.track = new
            if changed {
                self.artwork = nil
                self.lyrics = []
                self.upNext = []
                if let new {
                    self.loadExtras(new)
                    let image = await self.fetchArtwork(new.player)
                    if !Task.isCancelled, self.track?.id == new.id { self.artwork = image }
                }
            } else if self.artwork == nil, let new {
                self.artwork = await self.fetchArtwork(new.player)
            }
        }
    }

    func playPause() { command("playpause") }
    func nextTrack() { command("next track") }
    func previousTrack() { command("previous track") }

    func seek(to seconds: TimeInterval) {
        track?.position = seconds
        track?.updated = Date()
        command("set player position to \(Int(seconds))")
    }

    func setVolume(_ v: Int) {
        track?.volume = v
        command("set sound volume to \(v)")
    }

    /// Synced lyrics come from lrclib.net, a free public database, by title and artist.
    private func loadExtras(_ t: Track) {
        Task {
            var c = URLComponents(string: "https://lrclib.net/api/get")!
            c.queryItems = [.init(name: "track_name", value: t.title), .init(name: "artist_name", value: t.artist),
                            .init(name: "duration", value: String(Int(t.duration)))]
            struct Reply: Decodable { let syncedLyrics: String? }
            var request = URLRequest(url: c.url!)
            request.setValue("Gezira (macOS notch app)", forHTTPHeaderField: "User-Agent")
            if !t.title.isEmpty, let (data, _) = try? await URLSession.shared.data(for: request),
               let lrc = (try? JSONDecoder().decode(Reply.self, from: data))?.syncedLyrics, track?.id == t.id {
                lyrics = Lyrics.parse(lrc)
            }
        }
        // Spotify does not expose its queue to other apps.
        guard t.player == .music else { return }
        Task {
            let out = await run("""
            tell application id "com.apple.Music"
              set i to index of current track
              set n to count of tracks of current playlist
              set r to ""
              repeat with k from i + 1 to i + 6
                if k > n then exit repeat
                set r to r & (name of track k of current playlist) & linefeed
              end repeat
              return r
            end tell
            """)
            if track?.id == t.id { upNext = (out ?? "").split(whereSeparator: \.isNewline).map(String.init) }
        }
    }

    func setPreview(_ t: Track, lyrics: [LyricLine]) { track = t; self.lyrics = lyrics }

    func openPlayer() {
        let id = track?.player.rawValue ?? Player.allCases.compactMap {
            NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0.rawValue) == nil ? nil : $0.rawValue
        }.first
        if let id, let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) {
            NSWorkspace.shared.openApplication(at: url, configuration: .init())
        }
    }

    private func command(_ c: String) {
        guard let player = track?.player, player.isRunning else { return }
        Task {
            _ = await run("tell application id \"\(player.rawValue)\" to \(c)")
            refresh(preferring: player)
        }
    }

    private func fetch(_ player: Player) async -> Track? {
        let durationMs = player == .spotify ? "duration of t" : "((duration of t) * 1000)"
        let id = player == .spotify ? "id of t" : "persistent ID of t"
        let script = """
        tell application id "\(player.rawValue)"
          if player state is stopped then return ""
          set t to current track
          set d to 0
          set p to 0
          try
            set d to \(durationMs) as integer
          end try
          try
            set p to (player position * 1000) as integer
          end try
          set s to character id 31
          return (player state as text) & s & (\(id)) & s & (name of t) & s & (artist of t) & s & d & s & p & s & (sound volume as text)
        end tell
        """
        guard let out = await run(script) else { return nil }
        let f = out.components(separatedBy: "\u{1F}")
        guard f.count == 7 else { return nil }
        return Track(player: player, id: f[1], title: f[2], artist: f[3],
                     duration: (Double(f[4]) ?? 0) / 1000, position: (Double(f[5]) ?? 0) / 1000,
                     isPlaying: f[0] == "playing", updated: Date(), volume: Int(f[6]) ?? 50)
    }

    private func fetchArtwork(_ player: Player) async -> NSImage? {
        switch player {
        case .spotify:
            guard let s = await run("tell application id \"\(player.rawValue)\" to get artwork url of current track"),
                  let url = URL(string: s), url.scheme == "https",
                  let (data, _) = try? await URLSession.shared.data(from: url) else { return nil }
            return NSImage(data: data)
        case .music:
            let file = FileManager.default.temporaryDirectory.appendingPathComponent("gezira-artwork")
            try? FileManager.default.removeItem(at: file)
            _ = await run("""
            tell application id "\(player.rawValue)" to set d to raw data of artwork 1 of current track
            set f to open for access POSIX file "\(file.path)" with write permission
            write d to f
            close access f
            """)
            return (try? Data(contentsOf: file)).flatMap(NSImage.init(data:))
        }
    }

    private func run(_ script: String) async -> String? {
        let r = await Shell.run("/usr/bin/osascript", ["-e", script])
        let result = r.ok ? (r.output.trimmingCharacters(in: .newlines) as String?, false) : (nil, r.error.contains("-1743"))
        if result.0 != nil { permissionDenied = false } else if result.1 { permissionDenied = true }
        return result.0
    }
}
