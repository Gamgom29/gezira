using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Threading;

namespace Gezira;

/// <summary>The local line between AI apps and the island.
/// An AI app runs this program with `--mcp`; that copy has no interface. It speaks MCP on its standard input and output, and passes each
/// call to the running app through a pipe only this user can open. There is no network port.</summary>
public static class Bridge
{
    private const int Limit = 256 * 1024;
    public static string PipeName => Environment.GetEnvironmentVariable("GEZIRA_PIPE") ?? $"gezira.{Environment.UserName}.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";

    /// <summary>Up to the first line break, or null when it does not come.</summary>
    private static async Task<string?> ReadLine(Stream s, CancellationToken stop)
    {
        using var all = new MemoryStream();
        var chunk = new byte[16384];
        while (all.Length < Limit)
        {
            var n = await s.ReadAsync(chunk, stop);
            if (n == 0) return null;
            var end = Array.IndexOf(chunk, (byte)'\n', 0, n);
            all.Write(chunk, 0, end < 0 ? n : end);
            if (end >= 0) return Encoding.UTF8.GetString(all.ToArray());
        }
        return null;
    }

    /// <summary>The copy an AI app runs.</summary>
    public static int RunHelper()
    {
        using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        using var output = Console.OpenStandardOutput();
        var client = "";
        var version = typeof(Bridge).Assembly.GetName().Version!.ToString(3);
        while (input.ReadLine() is { } line)
        {
            if (line.Length == 0) continue;
            var who = client;
            var answer = Core.Mcp.Reply(line, version, ref client, (tool, arguments) =>
            {
                // Checked here too, so that a mistake is explained even while the app is closed.
                McpCommand.Parse(tool, arguments);
                return Ask(Core.Mcp.Text(new JsonObject { ["tool"] = tool, ["arguments"] = arguments.DeepClone(), ["client"] = who })).GetAwaiter().GetResult();
            });
            if (answer is null) continue;
            try { output.Write(Encoding.UTF8.GetBytes(answer + "\n")); output.Flush(); } catch (IOException) { break; }
        }
        return 0;
    }

    private static async Task<string> Ask(string request)
    {
        JsonObject? reply = null;
        try
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            await pipe.ConnectAsync(1500, stop.Token);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(request + "\n"), stop.Token);
            if (await ReadLine(pipe, stop.Token) is { } line) reply = JsonNode.Parse(line) as JsonObject;
        }
        catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or JsonException) { }
        if (Core.Mcp.String(reply?["text"]) is not { } text)
            throw new McpFailure("Gezira is not reachable. Ask the user to open the app, and to turn on the AI connection in its settings, on the page الربط.");
        return reply!["isError"] is JsonValue v && v.TryGetValue(out bool bad) && bad ? throw new McpFailure(text) : text;
    }

    /// <summary>The app's end of the line. It exists only while the user has the connection turned on.</summary>
    public sealed class Server(Func<McpCommand, string, string> answer)
    {
        private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        private CancellationTokenSource? stop;

        public void SetRunning(bool on)
        {
            if (on == stop is not null) return;
            stop?.Cancel();
            stop = on ? new() : null;
            if (stop is { } s) _ = Task.Run(() => Listen(s.Token));
        }

        private async Task Listen(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                NamedPipeServerStream? pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                    await pipe.WaitForConnectionAsync(stop);
                    var peer = pipe;
                    pipe = null;
                    _ = Serve(peer);
                }
                catch (OperationCanceledException) { }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write($"the AI connection: {e.Message}"); await Task.Delay(2000, CancellationToken.None); }
                finally { if (pipe is not null) await pipe.DisposeAsync(); }
            }
        }

        private async Task Serve(NamedPipeServerStream pipe)
        {
            await using (pipe)
            {
                try
                {
                    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    if (await ReadLine(pipe, limit.Token) is not { } line || JsonNode.Parse(line) is not JsonObject m || Core.Mcp.String(m["tool"]) is not { } tool) return;
                    var reply = new JsonObject();
                    try
                    {
                        var command = McpCommand.Parse(tool, m["arguments"] as JsonObject ?? []);
                        reply["text"] = await ui.InvokeAsync(() => answer(command, Core.Mcp.Line(m["client"], 24) ?? ""));
                    }
                    catch (McpFailure e) { reply["text"] = e.Message; reply["isError"] = true; }
                    await pipe.WriteAsync(Encoding.UTF8.GetBytes(Core.Mcp.Text(reply) + "\n"), limit.Token);
                    await pipe.FlushAsync(limit.Token);
                }
                catch (Exception e) when (e is IOException or OperationCanceledException or JsonException) { }
            }
        }
    }
}
