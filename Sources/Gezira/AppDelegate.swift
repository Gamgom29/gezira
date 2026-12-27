import AppKit

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private let model = AppModel()
    private var controller: NotchController?
    private var settings: SettingsWindow?

    func applicationDidFinishLaunching(_ notification: Notification) {
        // A second copy would draw a second island on top of the first.
        if let id = Bundle.main.bundleIdentifier,
           NSRunningApplication.runningApplications(withBundleIdentifier: id).count > 1 {
            NSApp.terminate(nil)
            return
        }
        installEditMenu()
        controller = NotchController(model: model)
        let settings = SettingsWindow(model: model)
        self.settings = settings
        model.hotKey.action = { [weak self] in self?.controller?.toggleFromKeyboard() }
        model.openSettings = { [weak self] page in
            self?.controller?.close()
            settings.show(page)
        }
        model.start()
    }

    func applicationWillTerminate(_ notification: Notification) {
        model.saveNow()
        model.stopBridge()
        model.keepAwake.stop()
    }

    /// Opening the app again from Finder shows its settings, since it has no Dock icon.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        model.openSettings(.general)
        return false
    }

    /// Copy, paste and select all in text fields come from the menu, even when no menu is visible.
    private func installEditMenu() {
        let edit = NSMenu(title: "Edit")
        for (title, action, key) in [("Undo", Selector(("undo:")), "z"), ("Cut", #selector(NSText.cut(_:)), "x"), ("Copy", #selector(NSText.copy(_:)), "c"),
                                     ("Paste", #selector(NSText.paste(_:)), "v"), ("Select All", #selector(NSText.selectAll(_:)), "a")] {
            edit.addItem(withTitle: title, action: action, keyEquivalent: key)
        }
        let window = NSMenu(title: "Window")
        window.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        let main = NSMenu()
        for m in [NSMenu(title: "Gezira"), edit, window] {
            let item = NSMenuItem()
            item.submenu = m
            main.addItem(item)
        }
        NSApp.mainMenu = main
    }
}
