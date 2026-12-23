import AppKit
import CoreAudio
import IOKit.ps
import IOKit.pwr_mgt
import Observation
import GeziraCore

// MARK: Battery

@MainActor @Observable
final class BatteryService {
    private(set) var percent: Int?
    private(set) var isCharging = false
    private(set) var isPluggedIn = false
    @ObservationIgnored var onPlug: (Int) -> Void = { _ in }
    @ObservationIgnored var onLow: (Int) -> Void = { _ in }
    @ObservationIgnored private var source: CFRunLoopSource?

    func start() {
        read(announce: false)
        let me = Unmanaged.passUnretained(self).toOpaque()
        source = IOPSNotificationCreateRunLoopSource({ ctx in
            let s = Unmanaged<BatteryService>.fromOpaque(ctx!).takeUnretainedValue()
            MainActor.assumeIsolated { s.read(announce: true) }
        }, me)?.takeRetainedValue()
        if let source { CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes) }
    }

    private func read(announce: Bool) {
        guard let info = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(),
              let list = IOPSCopyPowerSourcesList(info)?.takeRetainedValue() as? [CFTypeRef] else { return }
        for ps in list {
            guard let d = IOPSGetPowerSourceDescription(info, ps)?.takeUnretainedValue() as? [String: Any],
                  d[kIOPSTypeKey] as? String == kIOPSInternalBatteryType,
                  let now = d[kIOPSCurrentCapacityKey] as? Int, let top = d[kIOPSMaxCapacityKey] as? Int, top > 0 else { continue }
            let old = percent, wasPlugged = isPluggedIn
            let p = now * 100 / top
            percent = p
            isCharging = d[kIOPSIsChargingKey] as? Bool ?? false
            isPluggedIn = d[kIOPSPowerSourceStateKey] as? String == kIOPSACPowerValue
            guard announce, let old else { return }
            if isPluggedIn, !wasPlugged { onPlug(p) }
            for limit in [20, 10] where !isPluggedIn && old > limit && p <= limit { onLow(p); break }
        }
    }

    func setPreview(_ p: Int, charging: Bool) { percent = p; isCharging = charging; isPluggedIn = charging }
}

// MARK: Headphones

@MainActor @Observable
final class HeadphoneService {
    struct Device: Equatable { var name: String; var battery: Int? }
    private(set) var device: Device?
    @ObservationIgnored private var listener: AudioObjectPropertyListenerBlock?
    @ObservationIgnored private var hideTask: Task<Void, Never>?
    /// Shown beside the notch for a short while after connecting.
    private(set) var isFresh = false
    @ObservationIgnored var isEnabled: () -> Bool = { true }

    func start() {
        var a = Audio.address(kAudioHardwarePropertyDefaultOutputDevice)
        let l: AudioObjectPropertyListenerBlock = { [weak self] _, _ in MainActor.assumeIsolated { self?.update(announce: true) } }
        listener = l
        AudioObjectAddPropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &a, .main, l)
        update(announce: false)
    }

    private func update(announce: Bool) {
        guard let id = Audio.defaultDevice(input: false), let t: UInt32 = Audio.get(id, kAudioDevicePropertyTransportType, 0),
              t == kAudioDeviceTransportTypeBluetooth || t == kAudioDeviceTransportTypeBluetoothLE else {
            device = nil; isFresh = false
            return
        }
        let name = Audio.name(id)
        guard device?.name != name else { return }
        device = Device(name: name, battery: nil)
        guard announce, isEnabled() else { return }
        isFresh = true
        hideTask?.cancel()
        hideTask = Task { [weak self] in
            // The battery level is reported a moment after the connection.
            for _ in 0..<3 {
                if let b = await Self.battery(of: name) { self?.device?.battery = b; break }
                try? await Task.sleep(for: .seconds(2))
            }
            try? await Task.sleep(for: .seconds(8))
            if !Task.isCancelled { self?.isFresh = false }
        }
    }

    private static func battery(of name: String) async -> Int? {
        let r = await Shell.run("/usr/sbin/system_profiler", ["SPBluetoothDataType", "-json"])
        guard let root = try? JSONSerialization.jsonObject(with: Data(r.output.utf8)) as? [String: Any],
              let top = (root["SPBluetoothDataType"] as? [[String: Any]])?.first,
              let connected = top["device_connected"] as? [[String: [String: Any]]] else { return nil }
        let info = connected.compactMap { $0[name] }.first ?? [:]
        let levels = ["device_batteryLevelLeft", "device_batteryLevelRight", "device_batteryLevelMain"]
            .compactMap { (info[$0] as? String).flatMap { Int($0.filter(\.isNumber)) } }
        return levels.min()
    }

    func setPreview(_ d: Device) { device = d; isFresh = true }
}

enum Audio {
    static func address(_ s: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope = kAudioObjectPropertyScopeGlobal) -> AudioObjectPropertyAddress {
        .init(mSelector: s, mScope: scope, mElement: kAudioObjectPropertyElementMain)
    }
    static func get<T: BitwiseCopyable>(_ id: AudioObjectID, _ s: AudioObjectPropertySelector, _ initial: T, scope: AudioObjectPropertyScope = kAudioObjectPropertyScopeGlobal) -> T? {
        var a = address(s, scope), v = initial, size = UInt32(MemoryLayout<T>.size)
        return AudioObjectGetPropertyData(id, &a, 0, nil, &size, &v) == noErr ? v : nil
    }
    static func defaultDevice(input: Bool) -> AudioObjectID? {
        let id: AudioObjectID? = get(AudioObjectID(kAudioObjectSystemObject),
                                     input ? kAudioHardwarePropertyDefaultInputDevice : kAudioHardwarePropertyDefaultOutputDevice, 0)
        return id == 0 ? nil : id
    }
    static func name(_ id: AudioObjectID) -> String {
        var a = address(kAudioObjectPropertyName), size = UInt32(MemoryLayout<Unmanaged<CFString>?>.size)
        var v: Unmanaged<CFString>?
        return AudioObjectGetPropertyData(id, &a, 0, nil, &size, &v) == noErr ? (v?.takeRetainedValue() as String?) ?? "" : ""
    }
    static var isMicMuted: Bool {
        guard let id = defaultDevice(input: true) else { return false }
        let m: UInt32? = get(id, kAudioDevicePropertyMute, 0, scope: kAudioDevicePropertyScopeInput)
        return m == 1
    }
    /// Returns the new state, or nil when the microphone has no mute control.
    static func toggleMicMute() -> Bool? {
        guard let id = defaultDevice(input: true) else { return nil }
        var a = address(kAudioDevicePropertyMute, kAudioDevicePropertyScopeInput), v: UInt32 = isMicMuted ? 0 : 1
        guard AudioObjectSetPropertyData(id, &a, 0, nil, UInt32(MemoryLayout<UInt32>.size), &v) == noErr else { return nil }
        return isMicMuted
    }
}

// MARK: Shell

enum Shell {
    static func run(_ path: String, _ args: [String]) async -> (ok: Bool, output: String, error: String) {
        await Task.detached {
            let p = Process(), out = Pipe(), err = Pipe()
            p.executableURL = URL(fileURLWithPath: path)
            p.arguments = args
            p.standardOutput = out
            p.standardError = err
            guard (try? p.run()) != nil else { return (false, "", "") }
            let o = String(decoding: out.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
            let e = String(decoding: err.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
            p.waitUntilExit()
            return (p.terminationStatus == 0, o, e)
        }.value
    }
}

// MARK: Clipboard

@MainActor @Observable
final class ClipboardService {
    struct Item: Identifiable, Equatable { let id = UUID(); let text: String }
    /// Kept in memory only, so copied text never lands on disk.
    private(set) var items: [Item] = []
    @ObservationIgnored private var timer: Timer?
    @ObservationIgnored private var seen = NSPasteboard.general.changeCount
    @ObservationIgnored var cleans: () -> Bool = { true }
    @ObservationIgnored var onCleaned: () -> Void = {}

    private static let secret: Set<NSPasteboard.PasteboardType> = [.init("org.nspasteboard.ConcealedType"),
        .init("org.nspasteboard.TransientType"), .init("org.nspasteboard.AutoGeneratedType"), .init("com.agilebits.onepassword")]

    func setRunning(_ on: Bool) {
        timer?.invalidate(); timer = nil
        guard on else { items = []; return }
        seen = NSPasteboard.general.changeCount
        let t = Timer(timeInterval: 0.7, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.check() } }
        t.tolerance = 0.3
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    private func check() {
        let board = NSPasteboard.general
        guard board.changeCount != seen else { return }
        seen = board.changeCount
        let types = Set(board.types ?? [])
        guard types.isDisjoint(with: Self.secret), !types.contains(.fileURL), var text = board.string(forType: .string),
              !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        if cleans(), let clean = LinkCleaner.clean(text) {
            text = clean
            write(clean)
            onCleaned()
        }
        add(text)
    }

    private func add(_ text: String) {
        items.removeAll { $0.text == text }
        items.insert(Item(text: String(text.prefix(20_000))), at: 0)
        if items.count > 24 { items.removeLast(items.count - 24) }
    }

    func copy(_ item: Item) { write(item.text); add(item.text) }
    func remove(_ item: Item) { items.removeAll { $0.id == item.id } }
    func clear() { items = [] }

    func write(_ text: String) {
        let board = NSPasteboard.general
        board.clearContents()
        board.setString(text, forType: .string)
        seen = board.changeCount
    }

    func setPreview(_ texts: [String]) { items = texts.map { Item(text: $0) } }
}

// MARK: Machine monitor

@MainActor @Observable
final class MonitorService {
    struct Sample: Equatable { var cpu = 0.0, gpu = 0.0, memory = 0.0, down = 0.0, up = 0.0 }
    private(set) var samples: [Sample] = []
    private(set) var memoryUsed: UInt64 = 0
    let memoryTotal = ProcessInfo.processInfo.physicalMemory
    private(set) var diskFree: Int64 = 0
    private(set) var diskTotal: Int64 = 1
    private(set) var batteryHealth: Int?
    private(set) var batteryCycles: Int?
    private(set) var thermal = ProcessInfo.ThermalState.nominal
    var last: Sample { samples.last ?? Sample() }

    @ObservationIgnored private var timer: Timer?
    @ObservationIgnored private var cpuTicks: (busy: UInt64, total: UInt64)?
    @ObservationIgnored private var netBytes: (down: UInt64, up: UInt64, at: Date)?

    /// Samples only while its tab is on screen.
    func setRunning(_ on: Bool) {
        guard on != (timer != nil) else { return }
        timer?.invalidate(); timer = nil
        guard on else { cpuTicks = nil; netBytes = nil; return }
        readSlow()
        sample()
        let t = Timer(timeInterval: 1, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.sample() } }
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    private func sample() {
        var s = Sample()
        if let t = Self.readCPU() {
            if let old = cpuTicks, t.total > old.total, t.busy >= old.busy { s.cpu = Double(t.busy - old.busy) / Double(t.total - old.total) }
            cpuTicks = t
        }
        s.gpu = Self.readGPU()
        memoryUsed = Self.readMemory()
        s.memory = Double(memoryUsed) / Double(memoryTotal)
        let n = Self.readNetwork(), now = Date()
        if let old = netBytes, n.down >= old.down, n.up >= old.up {
            let dt = max(0.1, now.timeIntervalSince(old.at))
            s.down = Double(n.down - old.down) / dt
            s.up = Double(n.up - old.up) / dt
        }
        netBytes = (n.down, n.up, now)
        thermal = ProcessInfo.processInfo.thermalState
        samples.append(s)
        if samples.count > 40 { samples.removeFirst() }
    }

    private func readSlow() {
        let v = try? URL(fileURLWithPath: "/").resourceValues(forKeys: [.volumeAvailableCapacityForImportantUsageKey, .volumeTotalCapacityKey])
        diskFree = v?.volumeAvailableCapacityForImportantUsage ?? 0
        diskTotal = Int64(v?.volumeTotalCapacity ?? 1)
        let s = IOServiceGetMatchingService(kIOMainPortDefault, IOServiceMatching("AppleSmartBattery"))
        guard s != 0 else { return }
        defer { IOObjectRelease(s) }
        func int(_ k: String) -> Int? { IORegistryEntryCreateCFProperty(s, k as CFString, nil, 0)?.takeRetainedValue() as? Int }
        batteryCycles = int("CycleCount")
        if let full = int("NominalChargeCapacity") ?? int("AppleRawMaxCapacity"), let design = int("DesignCapacity"), design > 0 {
            batteryHealth = min(100, Int((Double(full) / Double(design) * 100).rounded()))
        }
    }

    nonisolated private static func readCPU() -> (busy: UInt64, total: UInt64)? {
        var info = host_cpu_load_info(), n = mach_msg_type_number_t(MemoryLayout<host_cpu_load_info>.size / MemoryLayout<integer_t>.size)
        let host = mach_host_self()
        defer { mach_port_deallocate(mach_task_self_, host) }
        let ok = withUnsafeMutablePointer(to: &info) { p in
            p.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { host_statistics(host, HOST_CPU_LOAD_INFO, $0, &n) }
        }
        guard ok == KERN_SUCCESS else { return nil }
        let t = info.cpu_ticks, busy = UInt64(t.0) + UInt64(t.1) + UInt64(t.3)
        return (busy, busy + UInt64(t.2))
    }

    nonisolated private static func readMemory() -> UInt64 {
        var info = vm_statistics64(), n = mach_msg_type_number_t(MemoryLayout<vm_statistics64>.size / MemoryLayout<integer_t>.size)
        let host = mach_host_self()
        defer { mach_port_deallocate(mach_task_self_, host) }
        let ok = withUnsafeMutablePointer(to: &info) { p in
            p.withMemoryRebound(to: integer_t.self, capacity: Int(n)) { host_statistics64(host, HOST_VM_INFO64, $0, &n) }
        }
        guard ok == KERN_SUCCESS else { return 0 }
        // Same meaning as "Memory Used" in Activity Monitor: app memory + wired + compressed.
        let app = UInt64(info.internal_page_count) - min(UInt64(info.internal_page_count), UInt64(info.purgeable_count))
        return (app + UInt64(info.wire_count) + UInt64(info.compressor_page_count)) * UInt64(getpagesize())
    }

    nonisolated private static func readGPU() -> Double {
        var it: io_iterator_t = 0
        guard IOServiceGetMatchingServices(kIOMainPortDefault, IOServiceMatching("IOAccelerator"), &it) == KERN_SUCCESS else { return 0 }
        defer { IOObjectRelease(it) }
        var best = 0
        while case let s = IOIteratorNext(it), s != 0 {
            defer { IOObjectRelease(s) }
            let stats = IORegistryEntryCreateCFProperty(s, "PerformanceStatistics" as CFString, nil, 0)?.takeRetainedValue() as? [String: Any]
            best = max(best, stats?["Device Utilization %"] as? Int ?? 0)
        }
        return Double(best) / 100
    }

    nonisolated private static func readNetwork() -> (down: UInt64, up: UInt64) {
        var head: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&head) == 0 else { return (0, 0) }
        defer { freeifaddrs(head) }
        var d: UInt64 = 0, u: UInt64 = 0, p = head
        while let i = p?.pointee {
            if i.ifa_addr?.pointee.sa_family == UInt8(AF_LINK), String(cString: i.ifa_name).hasPrefix("en"), let raw = i.ifa_data {
                let data = raw.assumingMemoryBound(to: if_data.self).pointee
                d += UInt64(data.ifi_ibytes); u += UInt64(data.ifi_obytes)
            }
            p = i.ifa_next
        }
        return (d, u)
    }

    func setPreview() {
        samples = (0..<40).map { let x = Double($0) / 5
            return Sample(cpu: 0.45 + 0.25 * sin(x), gpu: 0.3 + 0.12 * cos(x * 1.7), memory: 0.62, down: 900_000 * max(0, sin(x * 1.3)), up: 60_000 * abs(cos(x))) }
        memoryUsed = 14_700_000_000; readSlow()
    }
}

// MARK: Keep awake

@MainActor @Observable
final class KeepAwake {
    private(set) var isOn = false
    private(set) var until: Date?
    @ObservationIgnored private var assertion: IOPMAssertionID = 0
    @ObservationIgnored private var task: Task<Void, Never>?

    func start(minutes: Int?) {
        stop()
        guard IOPMAssertionCreateWithName(kIOPMAssertionTypePreventUserIdleDisplaySleep as CFString, IOPMAssertionLevel(kIOPMAssertionLevelOn),
                                          "Gezira" as CFString, &assertion) == kIOReturnSuccess else { return }
        isOn = true
        guard let minutes else { return }
        until = Date().addingTimeInterval(Double(minutes * 60))
        task = Task { [weak self] in
            try? await Task.sleep(for: .seconds(minutes * 60))
            if !Task.isCancelled { self?.stop() }
        }
    }

    func stop() {
        task?.cancel(); task = nil
        if isOn { IOPMAssertionRelease(assertion) }
        isOn = false
        until = nil
    }
}

// MARK: AirDrop arrivals

/// Watches Downloads for files that AirDrop put there. Off until the user turns it on, because macOS asks for folder access.
@MainActor
final class AirDropWatcher {
    private var source: DispatchSourceFileSystemObject?
    private var known: Set<String> = []
    var onArrival: (URL) -> Void = { _ in }
    private let folder = FileManager.default.urls(for: .downloadsDirectory, in: .userDomainMask)[0]

    func setRunning(_ on: Bool) {
        source?.cancel(); source = nil
        guard on else { return }
        let fd = open(folder.path, O_EVTONLY)
        guard fd >= 0 else { return }
        known = Set(names())
        let s = DispatchSource.makeFileSystemObjectSource(fileDescriptor: fd, eventMask: .write, queue: .main)
        s.setEventHandler { [weak self] in MainActor.assumeIsolated { self?.check() } }
        s.setCancelHandler { close(fd) }
        s.resume()
        source = s
    }

    private func names() -> [String] { (try? FileManager.default.contentsOfDirectory(atPath: folder.path)) ?? [] }

    private func check() {
        let now = Set(names())
        let new = now.subtracting(known)
        known = now
        if let hit = new.first(where: { !$0.hasPrefix(".") && Self.cameFromAirDrop(folder.appendingPathComponent($0)) }) {
            onArrival(folder.appendingPathComponent(hit))
        }
    }

    /// macOS marks received files with the agent that delivered them; for AirDrop that is "sharingd".
    static func cameFromAirDrop(_ url: URL) -> Bool {
        var b = [UInt8](repeating: 0, count: 512)
        let n = getxattr(url.path, "com.apple.quarantine", &b, b.count, 0, 0)
        return n > 0 && String(decoding: b[0..<n], as: UTF8.self).contains("sharingd")
    }
}
