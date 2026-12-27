import AppKit
import Carbon.HIToolbox
import SwiftUI

/// A key with its modifiers, as Carbon counts them.
struct Shortcut: Codable, Equatable {
    var isEnabled = true
    var key = UInt32(kVK_ANSI_G)
    var modifiers = UInt32(controlKey | optionKey)

    /// Nil for a key alone: that would take it from every app.
    init?(_ e: NSEvent) {
        let f = e.modifierFlags
        var m = 0
        if f.contains(.control) { m |= controlKey }
        if f.contains(.option) { m |= optionKey }
        if f.contains(.shift) { m |= shiftKey }
        if f.contains(.command) { m |= cmdKey }
        guard m & (controlKey | optionKey | cmdKey) != 0 else { return nil }
        key = UInt32(e.keyCode); modifiers = UInt32(m)
    }
    init() {}

    var name: String {
        let m = Int(modifiers)
        return (m & controlKey != 0 ? "⌃" : "") + (m & optionKey != 0 ? "⌥" : "") + (m & shiftKey != 0 ? "⇧" : "") + (m & cmdKey != 0 ? "⌘" : "") + keyName
    }

    private var keyName: String {
        switch Int(key) {
        case kVK_Space: return "Space"
        case kVK_Return: return "↩"
        case kVK_Tab: return "⇥"
        case kVK_Delete: return "⌫"
        case kVK_LeftArrow: return "←"
        case kVK_RightArrow: return "→"
        case kVK_UpArrow: return "↑"
        case kVK_DownArrow: return "↓"
        default: break
        }
        // The Latin letter, also while an Arabic layout is on.
        guard let source = TISCopyCurrentASCIICapableKeyboardLayoutInputSource()?.takeRetainedValue(),
              let raw = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else { return "\(key)" }
        let data = Unmanaged<CFData>.fromOpaque(raw).takeUnretainedValue() as Data
        var dead: UInt32 = 0, length = 0, chars = [UniChar](repeating: 0, count: 4)
        let status = data.withUnsafeBytes {
            UCKeyTranslate($0.bindMemory(to: UCKeyboardLayout.self).baseAddress!, UInt16(key), UInt16(kUCKeyActionDisplay), 0, UInt32(LMGetKbdType()), OptionBits(kUCKeyTranslateNoDeadKeysMask), &dead, 4, &length, &chars)
        }
        let s = String(utf16CodeUnits: chars, count: length).uppercased().trimmingCharacters(in: .whitespacesAndNewlines.union(.controlCharacters))
        return status == noErr && !s.isEmpty ? s : "\(key)"
    }
}

/// A shortcut that works in every app. It needs no permission, because the system only reports this one key.
@MainActor
final class HotKey {
    var action: () -> Void = {}
    private var ref: EventHotKeyRef?
    private var handler: EventHandlerRef?

    /// False when the system refuses the key.
    @discardableResult
    func set(_ s: Shortcut) -> Bool {
        if let ref { UnregisterEventHotKey(ref) }
        ref = nil
        guard s.isEnabled else { return true }
        if handler == nil {
            var type = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(GetApplicationEventTarget(), { _, _, me in
                MainActor.assumeIsolated { Unmanaged<HotKey>.fromOpaque(me!).takeUnretainedValue().action() }
                return noErr
            }, 1, &type, Unmanaged.passUnretained(self).toOpaque(), &handler)
        }
        return RegisterEventHotKey(s.key, s.modifiers, EventHotKeyID(signature: 0x475A5241, id: 1), GetApplicationEventTarget(), 0, &ref) == noErr
    }
}

/// Press it, then press the new keys. Esc leaves it as it was.
struct ShortcutRecorder: View {
    let model: AppModel
    @State private var monitor: Any?

    var body: some View {
        Button { monitor == nil ? start() : stop() } label: {
            Text(verbatim: monitor == nil ? "\u{2066}\(model.prefs.shortcut.name)\u{2069}" : "اضغط الاختصار الجديد").frame(minWidth: 90)
        }
        .disabled(!model.prefs.shortcut.isEnabled)
        .onDisappear(perform: stop)
        .accessibilityLabel("اختصار الكيبورد").accessibilityValue(model.prefs.shortcut.name)
    }

    private func start() {
        // Else pressing the current one would open the island.
        model.hotKey.set({ var s = model.prefs.shortcut; s.isEnabled = false; return s }())
        monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { e in
            if Int(e.keyCode) == kVK_Escape { stop() }
            else if let s = Shortcut(e) { model.prefs.shortcut = s; stop() }
            else { NSSound.beep() }
            return nil
        }
    }

    private func stop() {
        guard let m = monitor else { return }
        NSEvent.removeMonitor(m)
        monitor = nil
        model.applyShortcut()
    }
}
