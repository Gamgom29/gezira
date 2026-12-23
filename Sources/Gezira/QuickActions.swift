import AppKit
import Vision

/// One-tap system actions. Each runs only when the user presses it.
@MainActor
struct QuickAction: Identifiable {
    let id: String
    let name: String
    let symbol: String
    var isOn = false
    let run: () -> Void

    static func all(_ m: AppModel) -> [QuickAction] {
        [
            .init(id: "awake", name: "منع النوم", symbol: "cup.and.saucer.fill", isOn: m.keepAwake.isOn) { m.keepAwake.isOn ? m.keepAwake.stop() : m.keepAwake.start(minutes: nil) },
            .init(id: "focus", name: "ابدأ تركيز", symbol: "timer", isOn: m.pomodoro.countdown.isRunning) { m.togglePomodoro() },
            .init(id: "dark", name: "غامق/فاتح", symbol: "circle.lefthalf.filled") { Task { await toggleDarkMode(m) } },
            .init(id: "mic", name: "المايك", symbol: m.isMicMuted ? "mic.slash.fill" : "mic.fill", isOn: m.isMicMuted) { m.toggleMic() },
            .init(id: "color", name: "لون", symbol: "eyedropper") { pickColor(m) },
            .init(id: "ocr", name: "نص من الشاشة", symbol: "text.viewfinder") { Task { await readText(m) } },
            .init(id: "desktop", name: "خبّي الديسكتوب", symbol: "menubar.dock.rectangle", isOn: iconsHidden) { toggleDesktop() },
            .init(id: "shot", name: "سكرين شوت", symbol: "camera.viewfinder") {
                m.requestClose()
                Task { _ = await Shell.run("/usr/sbin/screencapture", ["-i", "-c"]) }
            },
            .init(id: "record", name: "تسجيل الشاشة", symbol: "record.circle") {
                m.requestClose()
                Task { _ = await Shell.run("/usr/bin/open", ["-b", "com.apple.screenshot.launcher"]) }
            },
            .init(id: "lock", name: "اقفل الشاشة", symbol: "lock.fill") { lockScreen() },
        ]
    }

    private static func toggleDarkMode(_ m: AppModel) async {
        let r = await Shell.run("/usr/bin/osascript", ["-e", "tell application \"System Events\" to tell appearance preferences to set dark mode to not dark mode"])
        if !r.ok { m.show(.init(symbol: "exclamationmark.triangle.fill", title: "محتاج إذن الأتمتة", color: .bad, sound: false), for: 4) }
    }

    private static func pickColor(_ m: AppModel) {
        m.requestClose()
        NSColorSampler().show { color in
            guard let c = color?.usingColorSpace(.sRGB) else { return }
            let hex = String(format: "#%02X%02X%02X", Int((c.redComponent * 255).rounded()), Int((c.greenComponent * 255).rounded()), Int((c.blueComponent * 255).rounded()))
            Task { @MainActor in
                m.clipboard.write(hex)
                m.show(.init(symbol: "eyedropper", title: "اللون اتنسخ", detail: hex, sound: false), for: 4)
            }
        }
    }

    private static func readText(_ m: AppModel) async {
        m.requestClose()
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("gezira-ocr-\(UUID().uuidString).png")
        defer { try? FileManager.default.removeItem(at: file) }
        _ = await Shell.run("/usr/sbin/screencapture", ["-i", "-x", file.path])
        guard FileManager.default.fileExists(atPath: file.path) else { return } // cancelled
        let text = await recognize(file)
        if text.isEmpty {
            m.show(.init(symbol: "text.viewfinder", title: "مفيش نص واضح", sound: false), for: 3)
        } else {
            m.clipboard.write(text)
            m.show(.init(symbol: "text.viewfinder", title: "النص اتنسخ", detailSymbol: "checkmark", color: .good, sound: false), for: 3)
        }
    }

    nonisolated static func recognize(_ file: URL) async -> String {
        await Task.detached {
            let r = VNRecognizeTextRequest()
            r.recognitionLevel = .accurate
            r.recognitionLanguages = ["ar-SA", "en-US"]
            r.automaticallyDetectsLanguage = true
            try? VNImageRequestHandler(url: file).perform([r])
            return (r.results ?? []).compactMap { $0.topCandidates(1).first?.string }.joined(separator: "\n")
        }.value
    }

    private static let windowManager = UserDefaults(suiteName: "com.apple.WindowManager")
    private static var iconsHidden: Bool { windowManager?.bool(forKey: "StandardHideDesktopIcons") ?? false }
    private static func toggleDesktop() { windowManager?.set(!iconsHidden, forKey: "StandardHideDesktopIcons") }

    private static func lockScreen() {
        guard let lib = dlopen("/System/Library/PrivateFrameworks/login.framework/login", RTLD_NOW), let f = dlsym(lib, "SACLockScreenImmediate") else { return }
        _ = unsafeBitCast(f, to: (@convention(c) () -> Int32).self)()
    }
}
