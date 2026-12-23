import AppKit
import GeziraCore
import Observation
import WebKit

/// Home shows the newest videos from each channel's public feed. Playing and searching open YouTube itself in a web view.
@MainActor @Observable
final class YouTubeService: NSObject, WKNavigationDelegate, WKUIDelegate {
    private(set) var videos: [(topic: String, video: YouTubeVideo)] = []
    private(set) var isLoading = false
    private(set) var loadFailed = false
    private(set) var isBrowsing = false
    private(set) var canGoBack = false
    var topic: String?

    @ObservationIgnored private var loadedAt = Date.distantPast
    @ObservationIgnored private var loadedChannels: [YouTubeChannel] = []
    @ObservationIgnored private var pausedByUs = false
    @ObservationIgnored private var backWatch: NSKeyValueObservation?
    @ObservationIgnored private(set) lazy var web: WKWebView = {
        let c = WKWebViewConfiguration()
        c.mediaTypesRequiringUserActionForPlayback = []
        c.preferences.isElementFullscreenEnabled = true
        let w = WKWebView(frame: .zero, configuration: c)
        w.customUserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.5 Safari/605.1.15"
        w.navigationDelegate = self
        w.uiDelegate = self
        w.pageZoom = 0.75 // so that the whole player fits
        w.allowsBackForwardNavigationGestures = true
        w.underPageBackgroundColor = .black
        backWatch = w.observe(\.canGoBack) { [weak self] w, _ in
            let can = w.canGoBack
            Task { @MainActor in self?.canGoBack = can }
        }
        return w
    }()

    func loadHome(_ channels: [YouTubeChannel], force: Bool = false) {
        guard !isLoading, force || channels != loadedChannels || Date().timeIntervalSince(loadedAt) > 1800 else { return }
        isLoading = true
        Task {
            var found: [(String, YouTubeVideo)] = []
            await withTaskGroup(of: (String, [YouTubeVideo]).self) { group in
                for c in channels {
                    group.addTask {
                        // The feed server refuses a request now and then, so try twice.
                        for _ in 0..<2 {
                            if let (data, r) = try? await URLSession.shared.data(from: c.feed), (r as? HTTPURLResponse)?.statusCode == 200 { return (c.topic, YouTube.parseFeed(data)) }
                            try? await Task.sleep(for: .seconds(1))
                        }
                        return (c.topic, [])
                    }
                }
                for await (topic, list) in group { found += list.map { (topic, $0) } }
            }
            isLoading = false
            loadFailed = found.isEmpty && !channels.isEmpty
            if !loadFailed {
                videos = found.sorted { $0.1.published > $1.1.published }.map { (topic: $0.0, video: $0.1) }
                loadedChannels = channels
                loadedAt = Date()
            }
        }
    }

    func open(_ url: URL) {
        isBrowsing = true
        web.load(URLRequest(url: url))
    }

    func submit(_ text: String) { if let url = YouTube.destination(for: text) { open(url) } }

    func goHome() {
        isBrowsing = false
        web.load(URLRequest(url: URL(string: "about:blank")!))
    }

    func back() { web.goBack() }

    func openInBrowser() {
        NSWorkspace.shared.open(isBrowsing ? web.url ?? URL(string: "https://www.youtube.com")! : URL(string: "https://www.youtube.com")!)
    }

    /// The island is closing: nobody can see or stop the video, so pause it and resume on return.
    func pauseForClose() {
        guard isBrowsing else { return }
        web.evaluateJavaScript("(()=>{const v=document.querySelector('video');if(v&&!v.paused){v.pause();return true}return false})()") { [weak self] r, _ in
            self?.pausedByUs = r as? Bool ?? false
        }
    }

    func resumeOnOpen() {
        guard isBrowsing, pausedByUs else { return }
        pausedByUs = false
        web.evaluateJavaScript("document.querySelector('video')?.play();0")
    }

    /// Finds the channel behind a link, a @handle or an ID.
    func resolveChannel(_ input: String, topic: String) async -> YouTubeChannel? {
        let t = input.trimmingCharacters(in: .whitespacesAndNewlines)
        var id = YouTube.channelID(inPage: "youtube.com/channel/" + t) ?? YouTube.channelID(inPage: t)
        if id == nil {
            let link = t.hasPrefix("@") ? "https://www.youtube.com/" + t : t.lowercased().hasPrefix("http") ? t : "https://" + t
            guard let url = URL(string: link.addingPercentEncoding(withAllowedCharacters: .urlFragmentAllowed.union(["%", "#"])) ?? link),
                  YouTube.isYouTube(url), let (data, _) = try? await URLSession.shared.data(from: url) else { return nil }
            id = YouTube.channelID(inPage: String(decoding: data, as: UTF8.self))
        }
        guard let id else { return nil }
        let channel = YouTubeChannel(id: id, name: t, topic: topic)
        guard let (data, _) = try? await URLSession.shared.data(from: channel.feed), let first = YouTube.parseFeed(data).first else { return nil }
        return YouTubeChannel(id: id, name: first.channel, topic: topic)
    }

    func setPreview(_ v: [(topic: String, video: YouTubeVideo)]) { videos = v; loadedAt = .distantFuture }

    // Sign-in and YouTube stay here; every other link goes to the user's browser.
    nonisolated static func staysInside(_ url: URL) -> Bool {
        guard let h = url.host?.lowercased() else { return true }
        return YouTube.isYouTube(url) || h == "accounts.google.com" || h == "consent.google.com" || h == "accounts.youtube.com"
    }

    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction, decisionHandler: @escaping @MainActor (WKNavigationActionPolicy) -> Void) {
        guard action.targetFrame?.isMainFrame ?? true, let url = action.request.url, !Self.staysInside(url) else { return decisionHandler(.allow) }
        if action.navigationType == .linkActivated, url.scheme == "https" || url.scheme == "http" { NSWorkspace.shared.open(url) }
        decisionHandler(.cancel)
    }

    func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration, for action: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if let url = action.request.url {
            if Self.staysInside(url) { webView.load(action.request) }
            else if url.scheme == "https" || url.scheme == "http" { NSWorkspace.shared.open(url) }
        }
        return nil
    }
}
