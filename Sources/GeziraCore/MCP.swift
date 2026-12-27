import Foundation

/// The Model Context Protocol, as far as the app needs it: JSON-RPC over lines, and tools only.
public enum MCP {
    static let versions = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"]
    public static let maxTasks = 30

    public struct Failure: Error, Equatable { public let message: String; public init(_ message: String) { self.message = message } }

    /// An AI app's settings file with this program added; everything else in it stays. Throws when the file cannot be read, so that it is left alone.
    public static func settings(_ file: Data?, adding program: String) throws -> Data {
        var all: [String: Any] = [:]
        if let file, !file.allSatisfy({ [9, 10, 13, 32].contains($0) }) {
            guard let o = try? JSONSerialization.jsonObject(with: file) as? [String: Any], o["mcpServers"] == nil || o["mcpServers"] is [String: Any] else { throw Failure("unreadable") }
            all = o
        }
        var servers = all["mcpServers"] as? [String: Any] ?? [:]
        servers["gezira"] = ["command": program, "args": ["--mcp"]] as [String: Any]
        all["mcpServers"] = servers
        return try JSONSerialization.data(withJSONObject: all, options: [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes])
    }

    // MARK: What can be asked

    public struct NewTask: Equatable, Sendable {
        public let title: String
        /// yyyy-MM-dd; nil is today.
        public let day: String?
        public let start: Int?
        public let end: Int?
    }

    public enum Command: Equatable, Sendable {
        case day(String?)
        case add([NewTask])
        case setDone(UUID, Bool)
        case startFocus(minutes: Int?)
        case stopFocus
        case alert(String)

        public init(name: String, arguments a: [String: Any]) throws {
            switch name {
            case "get_day": self = .day(try MCP.day(a["date"]))
            case "add_tasks":
                guard let list = a["tasks"] as? [[String: Any]], !list.isEmpty else { throw Failure("`tasks` must be a list with at least one task.") }
                guard list.count <= MCP.maxTasks else { throw Failure("At most \(MCP.maxTasks) tasks at a time.") }
                self = .add(try list.map { t in
                    guard let title = MCP.line(t["title"], 200) else { throw Failure("Every task needs a `title`.") }
                    let start = try MCP.minutes(t["start"]), end = try MCP.minutes(t["end"])
                    if end != nil, start == nil { throw Failure("\"\(title)\" has an `end` without a `start`.") }
                    if let start, let end, end <= start { throw Failure("\"\(title)\" ends before it starts.") }
                    return NewTask(title: title, day: try MCP.day(t["date"]), start: start, end: start.map { end ?? min(1440, $0 + 30) })
                })
            case "set_task_done":
                guard let id = (a["id"] as? String).flatMap(UUID.init) else { throw Failure("`id` must be a task's id from get_day.") }
                self = .setDone(id, a["done"] as? Bool ?? true)
            case "start_focus":
                guard let v = a["minutes"], !(v is NSNull) else { self = .startFocus(minutes: nil); return }
                guard let m = v as? Int, (1...120).contains(m) else { throw Failure("`minutes` must be from 1 to 120.") }
                self = .startFocus(minutes: m)
            case "stop_focus": self = .stopFocus
            case "show_alert":
                guard let text = MCP.line(a["text"], 60) else { throw Failure("`text` is empty.") }
                self = .alert(text)
            default: throw Failure("There is no tool named \(name).")
            }
        }
    }

    /// One line of plain text, cut to `limit`; nil when nothing is left.
    public static func line(_ v: Any?, _ limit: Int) -> String? {
        guard let s = v as? String else { return nil }
        let bad = CharacterSet.controlCharacters.union(.newlines)
        let t = String(String.UnicodeScalarView(s.unicodeScalars.map { bad.contains($0) ? " " : $0 })).trimmingCharacters(in: .whitespaces)
        return t.isEmpty ? nil : String(t.prefix(limit))
    }

    private static func day(_ v: Any?) throws -> String? {
        guard let v, !(v is NSNull) else { return nil }
        guard let s = v as? String, let d = DayKey.date(s), DayKey.of(d) == s else { throw Failure("A `date` must be a real day written yyyy-MM-dd.") }
        return s
    }

    private static func minutes(_ v: Any?) throws -> Int? {
        guard let v, !(v is NSNull) else { return nil }
        let p = (v as? String)?.split(separator: ":", omittingEmptySubsequences: false).map { Int($0) } ?? []
        guard p.count == 2, let h = p[0], let m = p[1], (0..<24).contains(h), (0..<60).contains(m) else { throw Failure("Times must be written HH:mm on the 24-hour clock.") }
        return h * 60 + m
    }

    // MARK: The conversation

    /// The answer to one line from the client; nil for a notification. `client` keeps the name it gives itself.
    public static func reply(to data: Data, version: String, client: inout String, call: (String, [String: Any]) throws -> String) -> Data? {
        guard let m = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { return error(NSNull(), -32700, "Parse error") }
        guard let method = m["method"] as? String else { return m["id"] == nil ? error(NSNull(), -32600, "Invalid request") : nil }
        guard let id = m["id"], !(id is NSNull) else { return nil }
        let params = m["params"] as? [String: Any] ?? [:]
        switch method {
        case "initialize":
            let info = params["clientInfo"] as? [String: Any]
            client = line(info?["title"], 24) ?? line(info?["name"], 24) ?? ""
            let asked = params["protocolVersion"] as? String ?? ""
            return result(id, ["protocolVersion": versions.contains(asked) ? asked : versions[0], "capabilities": ["tools": [String: Any]()],
                               "serverInfo": ["name": "gezira", "title": "Gezira", "version": version], "instructions": instructions])
        case "ping": return result(id, [:])
        case "tools/list": return result(id, ["tools": tools])
        case "tools/call":
            guard let name = params["name"] as? String else { return error(id, -32602, "Missing tool name") }
            do {
                return result(id, ["content": [["type": "text", "text": try call(name, params["arguments"] as? [String: Any] ?? [:])]], "isError": false])
            } catch {
                return result(id, ["content": [["type": "text", "text": (error as? Failure)?.message ?? "\(error)"]], "isError": true])
            }
        default: return error(id, -32601, "Method not found: \(method)")
        }
    }

    private static func result(_ id: Any, _ r: [String: Any]) -> Data { json(["jsonrpc": "2.0", "id": id, "result": r]) }
    private static func error(_ id: Any, _ code: Int, _ message: String) -> Data { json(["jsonrpc": "2.0", "id": id, "error": ["code": code, "message": message]]) }
    public static func json(_ o: Any) -> Data { (try? JSONSerialization.data(withJSONObject: o, options: [.sortedKeys, .withoutEscapingSlashes])) ?? Data("{}".utf8) }

    static let instructions = """
        Gezira shows the user's day around the notch of their Mac: prayer times, tasks and focus sessions on one line. \
        Call get_day before planning, and leave room around the prayers and the busy times. Write task titles in the user's language. \
        Tasks cannot be deleted from here.
        """

    static let tools: [[String: Any]] = {
        func tool(_ name: String, _ title: String, _ description: String, _ properties: [String: Any] = [:], required: [String] = [], readOnly: Bool = false) -> [String: Any] {
            ["name": name, "title": title, "description": description,
             "inputSchema": ["type": "object", "properties": properties, "required": required, "additionalProperties": false] as [String: Any],
             "annotations": ["readOnlyHint": readOnly, "destructiveHint": false, "openWorldHint": false]]
        }
        func string(_ d: String) -> [String: Any] { ["type": "string", "description": d] }
        let date = string("yyyy-MM-dd. Today when left out."), start = string("HH:mm, 24-hour clock"), end = string("HH:mm. Half an hour after the start when left out.")
        return [
            tool("get_day", "Read the day", "Prayer times, tasks, busy times from the calendar (without their titles) and the focus session of a day.", ["date": date], readOnly: true),
            tool("add_tasks", "Add tasks", "Adds tasks to the day's line. With a start time a task has its place on the line; without one it waits in the list.",
                 ["tasks": ["type": "array", "minItems": 1, "maxItems": maxTasks, "items": ["type": "object", "properties": ["title": string("A few words"), "date": date, "start": start, "end": end],
                                                                                           "required": ["title"], "additionalProperties": false] as [String: Any]] as [String: Any]], required: ["tasks"]),
            tool("set_task_done", "Tick a task", "Marks a task done, or not done.", ["id": string("The task's id from get_day"), "done": ["type": "boolean", "description": "True when left out"]], required: ["id"]),
            tool("start_focus", "Start focus", "Starts a focus session with a countdown beside the notch.", ["minutes": ["type": "integer", "minimum": 1, "maximum": 120, "description": "The user's own length when left out"]]),
            tool("stop_focus", "Stop focus", "Stops the focus session."),
            tool("show_alert", "Show an alert", "Shows one short line beside the notch for some seconds, for example when a long job is finished.", ["text": string("At most 60 characters")], required: ["text"]),
        ]
    }()
}
