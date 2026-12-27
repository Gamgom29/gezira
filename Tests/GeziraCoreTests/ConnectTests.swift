import Foundation
import Testing
@testable import GeziraCore

struct ConnectTests {
    private func ask(_ s: String, client: inout String, call: (String, [String: Any]) throws -> String = { n, _ in n }) -> [String: Any]? {
        MCP.reply(to: Data(s.utf8), version: "1", client: &client, call: call).flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
    }
    private func ask(_ s: String, call: (String, [String: Any]) throws -> String = { n, _ in n }) -> [String: Any]? { var c = ""; return ask(s, client: &c, call: call) }
    private func result(_ r: [String: Any]?) -> [String: Any] { r?["result"] as? [String: Any] ?? [:] }

    @Test func itIntroducesItself() {
        var client = ""
        let r = result(ask(#"{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"2025-06-18","clientInfo":{"name":"claude-code\n"}}}"#, client: &client))
        #expect(r["protocolVersion"] as? String == "2025-06-18" && client == "claude-code")
        #expect(result(ask(#"{"id":1,"method":"initialize","params":{"protocolVersion":"1999-01-01"}}"#))["protocolVersion"] as? String == MCP.versions[0])
        #expect(ask(#"{"jsonrpc":"2.0","method":"notifications/initialized"}"#) == nil)
    }

    @Test func everyToolListedCanBeCalled() throws {
        let tools = result(ask(#"{"id":"a","method":"tools/list"}"#))["tools"] as! [[String: Any]]
        let arguments: [String: [String: Any]] = ["add_tasks": ["tasks": [["title": "x"]]], "set_task_done": ["id": UUID().uuidString], "show_alert": ["text": "x"]]
        #expect(tools.count == 6)
        for t in tools { let n = t["name"] as! String; _ = try MCP.Command(name: n, arguments: arguments[n] ?? [:]) }
        #expect(tools.allSatisfy { ($0["annotations"] as! [String: Any])["destructiveHint"] as? Bool == false })
    }

    @Test func mistakesAreAnswered() {
        #expect((ask("not json")?["error"] as? [String: Any])?["code"] as? Int == -32700)
        #expect((ask(#"{"id":1,"method":"resources/list"}"#)?["error"] as? [String: Any])?["code"] as? Int == -32601)
        let r = result(ask(#"{"id":1,"method":"tools/call","params":{"name":"x"}}"#) { _, _ in throw MCP.Failure("no") })
        #expect(r["isError"] as? Bool == true)
        #expect(result(ask(#"{"id":1,"method":"tools/call","params":{"name":"get_day"}}"#))["isError"] as? Bool == false)
    }

    @Test func tasksAreChecked() throws {
        func add(_ t: [String: Any]) throws -> MCP.Command { try MCP.Command(name: "add_tasks", arguments: ["tasks": [t]]) }
        #expect(try add(["title": " الجيم\n", "start": "18:00"]) == .add([.init(title: "الجيم", day: nil, start: 1080, end: 1110)]))
        #expect(try add(["title": "x", "date": "2027-02-08", "start": "9:05", "end": "10:00"]) == .add([.init(title: "x", day: "2027-02-08", start: 545, end: 600)]))
        for bad: [String: Any] in [[:], ["title": " "], ["title": "x", "start": "25:00"], ["title": "x", "start": "9"], ["title": "x", "end": "9:00"],
                                   ["title": "x", "start": "9:00", "end": "8:00"], ["title": "x", "date": "2027-02-31"], ["title": "x", "date": "tomorrow"]] {
            #expect(throws: MCP.Failure.self) { try add(bad) }
        }
        #expect(throws: MCP.Failure.self) { try MCP.Command(name: "add_tasks", arguments: ["tasks": Array(repeating: ["title": "x"], count: 31)]) }
        #expect(throws: MCP.Failure.self) { try MCP.Command(name: "start_focus", arguments: ["minutes": 500]) }
        #expect(throws: MCP.Failure.self) { try MCP.Command(name: "delete_task", arguments: [:]) }
    }

    @Test func theSettingsFileKeepsWhatItHad() throws {
        func add(_ s: String?) throws -> [String: Any] { try JSONSerialization.jsonObject(with: MCP.settings(s.map { Data($0.utf8) }, adding: "/a b/Gezira")) as! [String: Any] }
        let kept = try add(#"{"preferences":{"x":1791734895673},"mcpServers":{"other":{"command":"y"},"gezira":{"command":"old"}}}"#), servers = kept["mcpServers"] as! [String: [String: Any]]
        #expect((kept["preferences"] as? [String: Any])?["x"] as? Int == 1791734895673)
        #expect(servers["other"]?["command"] as? String == "y" && servers["gezira"]?["command"] as? String == "/a b/Gezira")
        #expect(try add(nil).keys.sorted() == ["mcpServers"] && add(" \n").count == 1)
        for bad in ["{\"a\":1,{\"mcpServers\":{}}}", "[]", "{\"mcpServers\":[]}"] { #expect(throws: MCP.Failure.self) { try add(bad) } }
    }

    @Test func remindersBecomeTasks() {
        func task(_ m: Int, _ d: Int, _ h: Int? = nil, done: Bool = false) -> TaskItem? {
            TaskItem.reminder(id: UUID(), title: "x", due: DateComponents(year: 2027, month: m, day: d, hour: h, minute: h.map { _ in 45 }), isDone: done, today: "2027-02-10")
        }
        #expect(task(2, 10, 9)?.start == 585 && task(2, 10, 9)?.end == 615)
        #expect(task(2, 10, 23)?.end == 1440)
        #expect(task(2, 10)?.start == nil && task(2, 10)?.day == "2027-02-10")
        #expect(task(2, 3) != nil && task(2, 2) == nil)
        #expect(task(1, 1, 9, done: true)?.day == "2027-02-10")
        #expect(TaskItem.reminder(id: UUID(), title: "x", due: nil, isDone: false, today: "2027-02-10") == nil)
    }
}
