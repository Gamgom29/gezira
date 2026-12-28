using System.Text.Json;
using System.Text.Json.Nodes;

namespace Gezira.Core;

public sealed class McpFailure(string message) : Exception(message);

public abstract record McpCommand
{
    public sealed record NewTask(string Title, string? Day, int? Start, int? End);
    /// <summary>A null day is today.</summary>
    public sealed record Day(string? Date) : McpCommand;
    public sealed record Add(IReadOnlyList<NewTask> Tasks) : McpCommand;
    public sealed record SetDone(Guid Id, bool Done) : McpCommand;
    public sealed record StartFocus(int? Minutes) : McpCommand;
    public sealed record StopFocus : McpCommand;
    public sealed record Alert(string Text) : McpCommand;

    public static McpCommand Parse(string name, JsonObject a)
    {
        switch (name)
        {
            case "get_day": return new Day(ParseDay(a["date"]));
            case "add_tasks":
                if (a["tasks"] is not JsonArray { Count: > 0 } list) throw new McpFailure("`tasks` must be a list with at least one task.");
                if (list.Count > Mcp.MaxTasks) throw new McpFailure($"At most {Mcp.MaxTasks} tasks at a time.");
                return new Add([.. list.Select(n =>
                {
                    var title = Mcp.Line((n as JsonObject)?["title"], 200) ?? throw new McpFailure("Every task needs a `title`.");
                    int? start = ParseMinutes(n!["start"]), end = ParseMinutes(n["end"]);
                    if (end is not null && start is null) throw new McpFailure($"\"{title}\" has an `end` without a `start`.");
                    if (end <= start) throw new McpFailure($"\"{title}\" ends before it starts.");
                    return new NewTask(title, ParseDay(n["date"]), start, start is { } s ? end ?? Math.Min(1440, s + 30) : null);
                })]);
            case "set_task_done":
                if (!Guid.TryParse(Mcp.String(a["id"]), out var id)) throw new McpFailure("`id` must be a task's id from get_day.");
                return new SetDone(id, a["done"] is not JsonValue d || !d.TryGetValue(out bool done) || done);
            case "start_focus":
                if (a["minutes"] is null) return new StartFocus(null);
                if (a["minutes"] is not JsonValue v || !v.TryGetValue(out int m) || m is < 1 or > 120) throw new McpFailure("`minutes` must be from 1 to 120.");
                return new StartFocus(m);
            case "stop_focus": return new StopFocus();
            case "show_alert": return new Alert(Mcp.Line(a["text"], 60) ?? throw new McpFailure("`text` is empty."));
            default: throw new McpFailure($"There is no tool named {name}.");
        }
    }

    private static string? ParseDay(JsonNode? n)
    {
        if (n is null) return null;
        var s = Mcp.String(n);
        return s is not null && DayKey.Date(s) is not null ? s : throw new McpFailure("A `date` must be a real day written yyyy-MM-dd.");
    }

    private static int? ParseMinutes(JsonNode? n)
    {
        if (n is null) return null;
        var p = Mcp.String(n)?.Split(':') ?? [];
        return p.Length == 2 && int.TryParse(p[0], out var h) && int.TryParse(p[1], out var m) && h is >= 0 and < 24 && m is >= 0 and < 60
            ? h * 60 + m : throw new McpFailure("Times must be written HH:mm on the 24-hour clock.");
    }
}

/// <summary>The Model Context Protocol, as far as the app needs it: JSON-RPC over lines, and tools only.</summary>
public static class Mcp
{
    internal static readonly string[] Versions = ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];
    public const int MaxTasks = 30;

    public static string? String(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s : null;
    public static string Text(JsonNode n) => n.ToJsonString(Json.Options);

    /// <summary>One line of plain text, cut to `limit`; null when nothing is left.</summary>
    public static string? Line(JsonNode? n, int limit)
    {
        if (String(n) is not { } s) return null;
        var t = string.Concat(s.Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c)).Trim();
        if (t.Length > limit) t = t[..(char.IsHighSurrogate(t[limit - 1]) ? limit - 1 : limit)];
        return t.Length == 0 ? null : t;
    }

    /// <summary>An AI app's settings file with this program added; everything else in it stays. Throws when the file cannot be read, so that it is left alone.</summary>
    public static string Settings(string? file, string program)
    {
        var all = new JsonObject();
        if (!string.IsNullOrWhiteSpace(file))
        {
            try { all = JsonNode.Parse(file) as JsonObject ?? throw new McpFailure("unreadable"); }
            catch (JsonException) { throw new McpFailure("unreadable"); }
        }
        if (all["mcpServers"] is null) all["mcpServers"] = new JsonObject();
        if (all["mcpServers"] is not JsonObject servers) throw new McpFailure("unreadable");
        servers["gezira"] = new JsonObject { ["command"] = program, ["args"] = new JsonArray("--mcp") };
        return all.ToJsonString(new JsonSerializerOptions(Json.Options) { WriteIndented = true });
    }

    /// <summary>The answer to one line from the client; null for a notification. `client` keeps the name it gives itself.</summary>
    public static string? Reply(string line, string version, ref string client, Func<string, JsonObject, string> call)
    {
        JsonNode? parsed;
        try { parsed = JsonNode.Parse(line); } catch (JsonException) { return Error(null, -32700, "Parse error"); }
        if (parsed is not JsonObject m) return Error(null, -32600, "Invalid request");
        var id = m["id"];
        if (String(m["method"]) is not { } method) return id is null ? Error(null, -32600, "Invalid request") : null;
        if (id is null) return null;
        var p = m["params"] as JsonObject ?? [];
        switch (method)
        {
            case "initialize":
                var info = p["clientInfo"] as JsonObject;
                client = Line(info?["title"], 24) ?? Line(info?["name"], 24) ?? "";
                var asked = String(p["protocolVersion"]) ?? "";
                return Result(id, new JsonObject
                {
                    ["protocolVersion"] = Versions.Contains(asked) ? asked : Versions[0],
                    ["capabilities"] = new JsonObject { ["tools"] = new JsonObject() },
                    ["serverInfo"] = new JsonObject { ["name"] = "gezira", ["title"] = "Gezira", ["version"] = version },
                    ["instructions"] = Instructions,
                });
            case "ping": return Result(id, new JsonObject());
            case "tools/list": return Result(id, new JsonObject { ["tools"] = JsonNode.Parse(Tools) });
            case "tools/call":
                if (String(p["name"]) is not { } name) return Error(id, -32602, "Missing tool name");
                string text;
                var failed = false;
                try { text = call(name, p["arguments"] as JsonObject ?? []); }
                catch (McpFailure e) { text = e.Message; failed = true; }
                return Result(id, new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }), ["isError"] = failed });
            default: return Error(id, -32601, $"Method not found: {method}");
        }
    }

    private static string Result(JsonNode id, JsonObject r) => Text(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id.DeepClone(), ["result"] = r });
    private static string Error(JsonNode? id, int code, string message) =>
        // A null id must be written, which the shared options would leave to the node itself.
        new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id?.DeepClone(), ["error"] = new JsonObject { ["code"] = code, ["message"] = message } }.ToJsonString();

    private const string Instructions =
        "Gezira shows the user's day in an island at the top of their screen: prayer times, tasks and focus sessions on one line. " +
        "Call get_day before planning, and leave room around the prayers and the busy times. Write task titles in the user's language. " +
        "Tasks cannot be deleted from here.";

    private const string Tools = """
        [
          {"name":"get_day","title":"Read the day","description":"Prayer times, tasks, busy times from the calendar (without their titles) and the focus session of a day.",
           "inputSchema":{"type":"object","properties":{"date":{"type":"string","description":"yyyy-MM-dd. Today when left out."}},"required":[],"additionalProperties":false},
           "annotations":{"readOnlyHint":true,"destructiveHint":false,"openWorldHint":false}},
          {"name":"add_tasks","title":"Add tasks","description":"Adds tasks to the day's line. With a start time a task has its place on the line; without one it waits in the list.",
           "inputSchema":{"type":"object","properties":{"tasks":{"type":"array","minItems":1,"maxItems":30,"items":{"type":"object","properties":{
             "title":{"type":"string","description":"A few words"},"date":{"type":"string","description":"yyyy-MM-dd. Today when left out."},
             "start":{"type":"string","description":"HH:mm, 24-hour clock"},"end":{"type":"string","description":"HH:mm. Half an hour after the start when left out."}},
             "required":["title"],"additionalProperties":false}}},"required":["tasks"],"additionalProperties":false},
           "annotations":{"readOnlyHint":false,"destructiveHint":false,"openWorldHint":false}},
          {"name":"set_task_done","title":"Tick a task","description":"Marks a task done, or not done.",
           "inputSchema":{"type":"object","properties":{"id":{"type":"string","description":"The task's id from get_day"},"done":{"type":"boolean","description":"True when left out"}},"required":["id"],"additionalProperties":false},
           "annotations":{"readOnlyHint":false,"destructiveHint":false,"openWorldHint":false}},
          {"name":"start_focus","title":"Start focus","description":"Starts a focus session with a countdown in the island.",
           "inputSchema":{"type":"object","properties":{"minutes":{"type":"integer","minimum":1,"maximum":120,"description":"The user's own length when left out"}},"required":[],"additionalProperties":false},
           "annotations":{"readOnlyHint":false,"destructiveHint":false,"openWorldHint":false}},
          {"name":"stop_focus","title":"Stop focus","description":"Stops the focus session.",
           "inputSchema":{"type":"object","properties":{},"required":[],"additionalProperties":false},
           "annotations":{"readOnlyHint":false,"destructiveHint":false,"openWorldHint":false}},
          {"name":"show_alert","title":"Show an alert","description":"Shows one short line in the island for some seconds, for example when a long job is finished.",
           "inputSchema":{"type":"object","properties":{"text":{"type":"string","description":"At most 60 characters"}},"required":["text"],"additionalProperties":false},
           "annotations":{"readOnlyHint":false,"destructiveHint":false,"openWorldHint":false}}
        ]
        """;
}
