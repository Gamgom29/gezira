import AppKit
import GeziraCore

/// The local line between AI apps and the island.
/// An AI app runs this program with `--mcp`; that copy has no interface. It speaks MCP on its standard input and output, and passes each
/// call to the running app through a socket file only this user can open. There is no network port.
enum Bridge {
    static let limit = 256 * 1024
    static var defaultPath: String { JSONFile<Int>.folder.appendingPathComponent("mcp.sock").path }

    static func address(_ path: String) -> sockaddr_un? {
        var a = sockaddr_un()
        a.sun_family = sa_family_t(AF_UNIX)
        let bytes = Array(path.utf8)
        guard bytes.count < MemoryLayout.size(ofValue: a.sun_path) else { return nil }
        withUnsafeMutableBytes(of: &a.sun_path) { $0.copyBytes(from: bytes) }
        return a
    }

    static func open() -> Int32 {
        let fd = socket(AF_UNIX, SOCK_STREAM, 0)
        guard fd >= 0 else { return -1 }
        var on: Int32 = 1
        setsockopt(fd, SOL_SOCKET, SO_NOSIGPIPE, &on, socklen_t(MemoryLayout<Int32>.size))
        _ = fcntl(fd, F_SETFD, FD_CLOEXEC)
        return fd
    }

    static func setTimeout(_ fd: Int32, _ seconds: Int) {
        var t = timeval(tv_sec: seconds, tv_usec: 0)
        setsockopt(fd, SOL_SOCKET, SO_RCVTIMEO, &t, socklen_t(MemoryLayout<timeval>.size))
        setsockopt(fd, SOL_SOCKET, SO_SNDTIMEO, &t, socklen_t(MemoryLayout<timeval>.size))
    }

    static func write(_ fd: Int32, _ data: Data) -> Bool {
        data.withUnsafeBytes { p in
            var sent = 0
            while sent < p.count {
                let n = Darwin.write(fd, p.baseAddress! + sent, p.count - sent)
                if n < 0, errno == EINTR { continue }
                guard n > 0 else { return false }
                sent += n
            }
            return true
        }
    }

    /// Up to the first line break, or nil when it does not come.
    static func readLine(_ fd: Int32) -> Data? {
        var out = Data(), chunk = [UInt8](repeating: 0, count: 16384)
        while out.count < limit {
            let n = read(fd, &chunk, chunk.count)
            if n < 0, errno == EINTR { continue }
            guard n > 0 else { return nil }
            if let end = chunk[..<n].firstIndex(of: 10) { return out + chunk[..<end] }
            out.append(contentsOf: chunk[..<n])
        }
        return nil
    }

    // MARK: The copy an AI app runs

    static func runHelper() -> Never {
        // The self test has its own line.
        let path = ProcessInfo.processInfo.environment["GEZIRA_SOCKET"] ?? defaultPath
        var client = ""
        let version = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "0"
        while let line = Swift.readLine(strippingNewline: true) {
            guard !line.isEmpty else { continue }
            var name = client
            let answer = MCP.reply(to: Data(line.utf8), version: version, client: &name) { tool, arguments in
                // Checked here too, so that a mistake is explained even while the app is closed.
                _ = try MCP.Command(name: tool, arguments: arguments)
                return try ask(path, MCP.json(["tool": tool, "arguments": arguments, "client": client]))
            }
            client = name
            if let answer, !write(STDOUT_FILENO, answer + [10]) { break }
        }
        exit(0)
    }

    private static func ask(_ path: String, _ request: Data) throws -> String {
        let closed = MCP.Failure("Gezira is not reachable. Ask the user to open the app, and to turn on the AI connection in its settings, on the page الربط.")
        guard var a = address(path) else { throw closed }
        let fd = open()
        guard fd >= 0 else { throw closed }
        defer { close(fd) }
        setTimeout(fd, 10)
        let connected = withUnsafePointer(to: &a) { $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { connect(fd, $0, socklen_t(MemoryLayout<sockaddr_un>.size)) } }
        guard connected == 0, write(fd, request + [10]), let line = readLine(fd),
              let r = try? JSONSerialization.jsonObject(with: line) as? [String: Any], let text = r["text"] as? String else { throw closed }
        if r["isError"] as? Bool == true { throw MCP.Failure(text) }
        return text
    }
}

/// The app's end of the line. It exists only while the user has the connection turned on.
@MainActor
final class BridgeServer {
    private var source: DispatchSourceRead?
    private let queue = DispatchQueue(label: "gezira.bridge", attributes: .concurrent)
    private let path: String
    /// Answers one call, or throws `MCP.Failure`.
    private let answer: @MainActor (MCP.Command, String) throws -> String
    var isRunning: Bool { source != nil }

    init(path: String = Bridge.defaultPath, answer: @escaping @MainActor (MCP.Command, String) throws -> String) {
        self.path = path
        self.answer = answer
    }

    func setRunning(_ on: Bool) {
        guard on != isRunning else { return }
        if !on { source?.cancel(); source = nil; unlink(path); return }
        try? FileManager.default.createDirectory(at: URL(fileURLWithPath: path).deletingLastPathComponent(), withIntermediateDirectories: true)
        guard var a = Bridge.address(path) else { NSLog("Gezira: the socket path is too long"); return }
        let fd = Bridge.open()
        guard fd >= 0 else { return }
        // Left behind when the app did not quit by itself.
        unlink(path)
        let old = umask(0o177)
        let bound = withUnsafePointer(to: &a) { $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { bind(fd, $0, socklen_t(MemoryLayout<sockaddr_un>.size)) } }
        umask(old)
        guard bound == 0, listen(fd, 8) == 0 else { NSLog("Gezira: the AI connection failed to start: \(errno)"); close(fd); return }
        _ = fcntl(fd, F_SETFL, O_NONBLOCK)
        let s = DispatchSource.makeReadSource(fileDescriptor: fd, queue: queue)
        let queue = queue, answer = answer
        s.setEventHandler {
            let peer = accept(fd, nil, nil)
            guard peer >= 0 else { return }
            queue.async { Self.serve(peer, answer) }
        }
        s.setCancelHandler { close(fd) }
        s.resume()
        source = s
    }

    private nonisolated static func serve(_ fd: Int32, _ answer: @escaping @MainActor (MCP.Command, String) throws -> String) {
        defer { close(fd) }
        var user: uid_t = 0, group: gid_t = 0, on: Int32 = 1
        guard getpeereid(fd, &user, &group) == 0, user == getuid() else { return }
        _ = fcntl(fd, F_SETFL, 0)
        setsockopt(fd, SOL_SOCKET, SO_NOSIGPIPE, &on, socklen_t(MemoryLayout<Int32>.size))
        Bridge.setTimeout(fd, 5)
        guard let line = Bridge.readLine(fd), let m = try? JSONSerialization.jsonObject(with: line) as? [String: Any], let tool = m["tool"] as? String else { return }
        var reply: [String: Any]
        do {
            let command = try MCP.Command(name: tool, arguments: m["arguments"] as? [String: Any] ?? [:]), client = MCP.line(m["client"], 24) ?? ""
            reply = ["text": try DispatchQueue.main.sync { try MainActor.assumeIsolated { try answer(command, client) } }]
        } catch { reply = ["text": (error as? MCP.Failure)?.message ?? "\(error)", "isError": true] }
        _ = Bridge.write(fd, MCP.json(reply) + [10])
    }
}

// MARK: What the calls do

extension AppModel {
    func answer(_ command: MCP.Command, from client: String) throws -> String {
        let who = client.isEmpty ? "الـAI" : client
        func say(_ o: Any) -> String { String(decoding: MCP.json(o), as: UTF8.self) }
        tick(Date())
        switch command {
        case .day(let day): return say(describe(day ?? today))
        case .add(let new):
            let ids = new.map { addTask($0.title, start: $0.start, end: $0.end, day: $0.day) }
            show(.init(symbol: "sparkles", title: new.count == 1 ? new[0].title : "\(new.count) تاسكات جديدة", detail: who, color: .task, sound: false))
            return say(["added": zip(new, ids).map { t, id in ["title": t.title, "date": t.day ?? today, "id": id?.uuidString ?? NSNull()] as [String: Any] }])
        case .setDone(let id, let done):
            guard let t = (records.tasks + reminders.tasks).first(where: { $0.id == id }) else { throw MCP.Failure("There is no task with this id. Call get_day for the current ones.") }
            if t.isDone != done { toggleTask(t) }
            return say(["title": t.title, "done": done])
        case .startFocus(let minutes):
            guard !pomodoro.countdown.isRunning else { throw MCP.Failure("A focus session is already running, with \(Countdown.format(pomodoro.countdown.remaining(at: now))) left.") }
            pomodoro.reset(prefs.focus)
            if let minutes { pomodoro.setWork(minutes: minutes) }
            pomodoro.toggle(at: now)
            return say(["minutes": Int(pomodoro.countdown.duration / 60)])
        case .stopFocus:
            guard pomodoro.countdown.isActive else { return say(["stopped": false]) }
            pomodoro.reset(prefs.focus)
            return say(["stopped": true])
        case .alert(let text):
            show(.init(symbol: "sparkles", title: text, detail: who), for: 12)
            return say(["shown": true])
        }
    }

    private func describe(_ day: String) -> [String: Any] {
        let date = DayKey.date(day)!, prayers = PrayerDay(date: date, city: city, hijriShift: prefs.hijriShift)
        func time(_ m: Int) -> String { String(format: "%02d:%02d", m / 60 % 24, m % 60) }
        // On the Mac's clock, like the tasks, also when the city is somewhere else.
        func time(_ d: Date) -> String { time(Self.minute(d)) }
        var out: [String: Any] = [
            "date": day, "today": today, "now": time(now), "city": city.name,
            "hijri": String(format: "%04d-%02d-%02d", prayers.hijri.year, prayers.hijri.month, prayers.hijri.day),
            "prayers": prayers.moments.map { ["name": $0.name, "time": time($0.date)] },
            "tasks": allTasks(for: day).map { t in
                var o: [String: Any] = ["id": t.id.uuidString, "title": t.title, "done": t.isDone, "source": reminders.contains(t) ? "reminders" : "gezira"]
                if t.day != day { o["late_from"] = t.day }
                if let s = t.start { o["start"] = time(s) }
                if let e = t.end { o["end"] = e == 1440 ? "24:00" : time(e) }
                return o
            },
        ]
        // Only when, never what.
        if let busy = calendar.busy(on: day) { out["busy"] = busy.map { ["start": time($0.start), "end": time($0.end)] } }
        if day == today, pomodoro.countdown.isActive {
            out["focus"] = ["left": Countdown.format(pomodoro.countdown.remaining(at: now)), "running": pomodoro.countdown.isRunning, "break": pomodoro.phase != .work]
        }
        return out
    }
}
