import AppKit
import SwiftUI

private final class IslandPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
    // AppKit would otherwise push the window below the menu bar.
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
}

private final class IslandHostingView: NSHostingView<IslandRoot> {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

/// Owns the transparent panel around the notch and decides when the island opens and closes.
@MainActor
final class NotchController {
    private let model: AppModel
    let panel: NSPanel
    private var monitors: [Any] = []
    private(set) var screenFrame = NSRect.zero
    private var openTask: Task<Void, Never>?
    private var closeTask: Task<Void, Never>?
    private var watchdog: Timer?
    /// Replaced by the self test, which must not move the user's pointer.
    var pointer: () -> NSPoint = { NSEvent.mouseLocation }
    /// Opened by the shortcut: it stays until Esc, the shortcut again, or a click elsewhere, wherever the pointer is.
    private(set) var isHeld = false
    private var dragCountAtMouseDown = NSPasteboard(name: .drag).changeCount

    init(model: AppModel) {
        self.model = model
        panel = IslandPanel(contentRect: NSRect(x: 0, y: 0, width: 800, height: 600),
                            styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.isMovable = false
        panel.animationBehavior = .none // it is taken off screen for a moment to give back the keyboard
        panel.hidesOnDeactivate = false
        panel.becomesKeyOnlyIfNeeded = true
        panel.acceptsMouseMovedEvents = true
        panel.ignoresMouseEvents = true
        panel.level = .init(rawValue: NSWindow.Level.mainMenu.rawValue + 3)
        panel.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        panel.contentView = IslandHostingView(rootView: IslandRoot(model: model))

        model.requestClose = { [weak self] in self?.close() }
        place()
        panel.orderFrontRegardless()
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification,
                                               object: nil, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated { self?.place() }
        }
        watchMouse()
    }

    /// Uses the display with a notch, or draws a notch-sized island on the main display.
    private func place() {
        guard let screen = NSScreen.screens.first(where: { $0.safeAreaInsets.top > 0 }) ?? NSScreen.screens.first
        else { return }
        screenFrame = screen.frame
        if let left = screen.auxiliaryTopLeftArea, let right = screen.auxiliaryTopRightArea {
            model.notch = CGSize(width: screen.frame.width - left.width - right.width, height: screen.safeAreaInsets.top)
        } else {
            model.notch = CGSize(width: 185, height: max(24, screen.frame.maxY - screen.visibleFrame.maxY))
        }
        model.screen = screen.frame.size
        // Covers the whole screen but is transparent, and ignores the mouse outside the island.
        panel.setFrame(screenFrame, display: true)
    }

    // MARK: Mouse

    private func watchMouse() {
        let events: NSEvent.EventTypeMask = [.mouseMoved, .leftMouseDown, .leftMouseDragged, .leftMouseUp]
        if let m = NSEvent.addGlobalMonitorForEvents(matching: events, handler: { [weak self] e in
            MainActor.assumeIsolated { self?.handle(e) }
        }) { monitors.append(m) }
        if let m = NSEvent.addLocalMonitorForEvents(matching: events, handler: { [weak self] e in
            MainActor.assumeIsolated { self?.handle(e) }
            return e
        }) { monitors.append(m) }
        if let m = NSEvent.addLocalMonitorForEvents(matching: .keyDown, handler: { [weak self] e in
            guard e.keyCode == 53 else { return e }
            let window = e.windowNumber
            let closes = MainActor.assumeIsolated {
                guard let self, window == self.panel.windowNumber, self.isHeld || self.isTyping else { return false }
                self.close()
                return true
            }
            return closes ? nil : e
        }) { monitors.append(m) }
    }

    /// Opens today with the cursor in the task field, or closes it again. The self test must not take the keyboard.
    func toggleFromKeyboard(takesKeyboard: Bool = true) {
        if model.isOpen, isHeld { close(); return }
        isHeld = true
        model.tab = .home; model.showsWeek = false; model.reading = nil
        if !model.isOpen { open() }
        guard takesKeyboard else { return }
        panel.makeKey()
        Task { [weak self] in
            // Once the field is on screen.
            try? await Task.sleep(for: .milliseconds(120))
            guard let self, self.isHeld else { return }
            self.model.wantsTaskField += 1
        }
    }

    private func handle(_ event: NSEvent) {
        if event.type == .leftMouseDown { dragCountAtMouseDown = NSPasteboard(name: .drag).changeCount }
        if event.type == .leftMouseDown, isTyping || isHeld, !pointerIsInside(margin: 6) { isHeld = false; panel.makeFirstResponder(nil) }
        evaluate(draggingFile: event.type == .leftMouseDragged && isDraggingFile)
    }

    private var isDraggingFile: Bool {
        let board = NSPasteboard(name: .drag)
        return board.changeCount != dragCountAtMouseDown && board.types?.contains(.fileURL) == true
    }

    /// True when the pointer is over the visible shape, `margin` points around it included.
    private func pointerIsInside(margin: CGFloat) -> Bool {
        let p = pointer()
        guard p.y <= screenFrame.maxY + 2 else { return false }
        let x = abs(p.x - screenFrame.midX), depth = screenFrame.maxY - p.y
        let size = model.islandSize
        return x <= size.width / 2 + margin && depth <= size.height + margin
    }

    /// Typing keeps the island open even when the pointer wanders off.
    private var isTyping: Bool { panel.isKeyWindow && panel.firstResponder is NSText }

    func evaluate(draggingFile: Bool = false) {
        let buttonDown = NSEvent.pressedMouseButtons != 0
        let inside = pointerIsInside(margin: draggingFile ? 40 : model.isOpen ? 6 : 0)
        // Everything outside the shape must stay clickable for the apps below.
        if panel.ignoresMouseEvents == inside { panel.ignoresMouseEvents = !inside }

        if inside {
            closeTask?.cancel(); closeTask = nil
            guard !model.isOpen else { return }
            if draggingFile {
                model.tab = .files
                open()
            } else if !buttonDown, openTask == nil {
                // A short dwell so that passing by to the menu bar does not open it.
                openTask = Task { [weak self] in
                    try? await Task.sleep(for: .milliseconds(130))
                    guard let self, !Task.isCancelled else { return }
                    self.openTask = nil
                    if self.pointerIsInside(margin: 0), NSEvent.pressedMouseButtons == 0 { self.open() }
                }
            }
        } else {
            openTask?.cancel(); openTask = nil
            guard model.isOpen, !model.isPinned, !isTyping, !isHeld, !buttonDown, closeTask == nil else { return }
            closeTask = Task { [weak self] in
                try? await Task.sleep(for: .milliseconds(280))
                guard let self, !Task.isCancelled else { return }
                self.closeTask = nil
                if !self.pointerIsInside(margin: 6), !self.model.isPinned, !self.isTyping, !self.isHeld, NSEvent.pressedMouseButtons == 0 { self.close() }
            }
        }
    }

    private func open() {
        openTask?.cancel(); openTask = nil
        NSHapticFeedbackManager.defaultPerformer.perform(.alignment, performanceTime: .now)
        model.opened()
        // Mouse events can be missed (Mission Control, another app grabbing them), so also check on a timer.
        watchdog?.invalidate()
        let timer = Timer(timeInterval: 0.25, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.evaluate() }
        }
        RunLoop.main.add(timer, forMode: .common)
        watchdog = timer
    }

    func close() {
        guard model.isOpen else { return }
        openTask?.cancel(); openTask = nil
        closeTask?.cancel(); closeTask = nil
        watchdog?.invalidate(); watchdog = nil
        isHeld = false
        panel.makeFirstResponder(nil)
        model.closed()
        panel.ignoresMouseEvents = true
        guard panel.isKeyWindow else { return }
        // Hand the keyboard back to the user's app once the closing animation is over.
        Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(450))
            guard let self, !self.model.isOpen, self.panel.isKeyWindow else { return }
            self.panel.orderOut(nil)
            self.panel.orderFrontRegardless()
        }
    }
}
