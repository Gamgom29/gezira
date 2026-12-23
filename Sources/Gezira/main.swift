import AppKit

MainActor.assumeIsolated {
    let app = NSApplication.shared
    if let dir = ProcessInfo.processInfo.environment["GEZIRA_SNAPSHOT"] {
        Snapshot.render(to: URL(fileURLWithPath: dir))
        exit(0)
    }
    if let dir = ProcessInfo.processInfo.environment["GEZIRA_SELFTEST"] {
        app.setActivationPolicy(.accessory)
        Task { await SelfTest.run(folder: URL(fileURLWithPath: dir)) }
        app.run()
    }
    let delegate = AppDelegate()
    app.delegate = delegate
    app.setActivationPolicy(.accessory)
    withExtendedLifetime(delegate) { app.run() }
}
