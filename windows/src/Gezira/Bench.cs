using System.Diagnostics;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Gezira;

/// <summary>Development aid: GEZIRA_BENCH=&lt;file&gt; opens, turns the pages of and closes a real island with sample data, writes how smooth it was, and exits.</summary>
public static class Bench
{
    public static int Run(string file)
    {
        var app = Program.NewApp();
        var m = Snapshot.Sample();
        var island = new IslandWindow(m) { IsBench = true };
        var lines = new List<string> { $"started in {(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms, graphics tier {RenderCapability.Tier >> 16}, {Environment.ProcessorCount} threads" };
        var frames = new List<double>();
        var clock = Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        CompositionTarget.Rendering += (_, e) => { var t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; last = t; frames.Add(clock.Elapsed.TotalMilliseconds); };
        async Task Step(string name, Action act, int length = 600)
        {
            await Task.Delay(700);
            frames.Clear();
            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            var from = clock.Elapsed.TotalMilliseconds;
            act();
            var call = clock.Elapsed.TotalMilliseconds - from;
            await Task.Delay(length);
            var seen = frames.Where(f => f >= from && f <= from + length).ToList();
            var gaps = seen.Zip(seen.Skip(1), (a, b) => b - a).DefaultIfEmpty(length).ToList();
            var used = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
            lines.Add($"{name,-14} blocked {call,5:0} ms, first frame {(seen.Count > 0 ? seen[0] - from : -1),5:0} ms, {seen.Count * 1000.0 / length,4:0} fps, worst gap {gaps.Max(),4:0} ms, late {gaps.Count(g => g > 25),2}, cpu {used,4:0} ms");
        }
        // GEZIRA_BENCH_SHOTS: what is really on the screen, over a backdrop of its own so that nothing of the user's is in it.
        var shots = Environment.GetEnvironmentVariable("GEZIRA_BENCH_SHOTS");
        var back = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Background = Brushes.Teal, Left = 380, Top = 0, Width = 1160, Height = 420 };
        void Shoot(string name)
        {
            island.Topmost = false; island.Topmost = true;
            Native.DwmFlush(); Native.DwmFlush();
            using var b = new System.Drawing.Bitmap(1160, 420);
            using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(380, 0, 0, 0, b.Size);
            b.Save(Path.Combine(shots!, name + ".png"));
        }
        island.Loaded += async (_, _) =>
        {
            await Task.Delay(1500);
            if (shots is not null)
            {
                back.Show();
                await Task.Delay(300); Shoot("real-closed");
                island.OpenIsland(); await Task.Delay(130); Shoot("real-opening"); await Task.Delay(700); Shoot("real-open");
                var h = new System.Windows.Interop.WindowInteropHelper(island).Handle;
                string Under() => Native.WindowFromPoint(new() { X = 960, Y = 200 }) == h ? "island" : "what is below";
                var style = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                lines.Add($"style {style:X}: a click reaches the {Under()}");
                Native.SetWindowLong(h, Native.GWL_EXSTYLE, style | Native.WS_EX_TRANSPARENT);
                lines.Add($"style {Native.GetWindowLong(h, Native.GWL_EXSTYLE):X}: a click reaches {Under()}");
                Native.SetWindowLong(h, Native.GWL_EXSTYLE, style);
                island.CloseIsland(); await Task.Delay(130); Shoot("real-closing"); await Task.Delay(800); Shoot("real-closed-again");
                back.Close();
            }
            for (var i = 1; i <= 4; i++) { await Step($"open {i}", island.OpenIsland); await Step($"close {i}", island.CloseIsland); }
            await Step("open", island.OpenIsland);
            foreach (var t in new[] { Tab.Prayer, Tab.Calendar, Tab.Media, Tab.Focus, Tab.Files, Tab.Games, Tab.Tools, Tab.Home }) await Step(t.ToString(), () => { m.Tab = t; m.Notify(); });
            await Step("still", () => { }, 2000);
            await Step("close", island.CloseIsland);
            lines.Add($"memory {Process.GetCurrentProcess().PrivateMemorySize64 >> 20} MB");
            File.WriteAllLines(file, lines);
            app.Shutdown();
        };
        island.Show();
        return app.Run();
    }
}
