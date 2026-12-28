using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Gezira;

public sealed class BatteryService
{
    /// <summary>Null on a computer without a battery.</summary>
    public int? Percent { get; private set; }
    public bool IsPluggedIn { get; private set; }
    public Action<int> OnPlug = _ => { };
    public Action<int> OnLow = _ => { };
    private bool isPreview;

    public void Read(bool announce = true)
    {
        if (isPreview || !Native.GetSystemPowerStatus(out var s)) return;
        int? old = Percent;
        var was = IsPluggedIn;
        // 128 is no battery, 255 unknown.
        Percent = (s.Flag & 128) != 0 || s.Percent > 100 ? null : s.Percent;
        IsPluggedIn = s.Line == 1;
        if (!announce || old is not { } o || Percent is not { } p) return;
        if (IsPluggedIn && !was) OnPlug(p);
        if (!IsPluggedIn && new[] { 20, 10 }.Any(limit => o > limit && p <= limit)) OnLow(p);
    }

    public void SetPreview(int p, bool charging) { isPreview = true; Percent = p; IsPluggedIn = charging; }
}

public sealed class HeadphoneService
{
    public sealed record Device(string Id, string Name, int? Battery);
    public Device? Current { get; private set; }
    /// <summary>Shown in the closed island for a short while after connecting.</summary>
    public bool IsFresh => until > DateTime.Now;
    public Func<bool> IsEnabled = () => true;
    private DateTime until;
    private bool isPreview, hasRead;

    public void Read()
    {
        if (isPreview) return;
        var o = Audio.Current();
        var d = o is { IsHeadphones: true } h ? new Device(h.Id, h.Name, h.Battery is > 0 and <= 100 ? h.Battery : null) : null;
        // Something already on the ears when the app starts is no news.
        if (hasRead && d is not null && d.Id != Current?.Id && IsEnabled()) until = DateTime.Now.AddSeconds(10);
        if (d is null) until = default;
        Current = d;
        hasRead = true;
    }

    public void SetPreview(Device d) { isPreview = true; Current = d; until = DateTime.MaxValue; }
}

/// <summary>Kept in memory only, so copied text never lands on disk.</summary>
public sealed class ClipboardService
{
    public sealed record Item(Guid Id, string Text);
    public List<Item> Items { get; } = [];
    public Func<bool> Cleans = () => true;
    public Action OnCleaned = () => { };
    public Action Changed = () => { };
    public bool IsRunning { get; set; }
    private string? ours;

    /// <summary>Formats with which password managers ask others not to keep a copy.</summary>
    private static readonly string[] Secret = ["ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore"];

    public async void Check()
    {
        if (!IsRunning) return;
        // The program that copied may still hold the clipboard.
        for (var i = 0; i < 4; i++)
        {
            try { Read(); return; }
            catch (Exception e) when (e is COMException or OutOfMemoryException or ExternalException) { await Task.Delay(60); }
        }
    }

    private void Read()
    {
        var d = Clipboard.GetDataObject();
        if (d is null || Secret.Any(f => d.GetDataPresent(f)) || d.GetDataPresent(DataFormats.FileDrop) || !d.GetDataPresent(DataFormats.UnicodeText)) return;
        if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is MemoryStream { Length: >= 4 } m && BitConverter.ToInt32(m.ToArray()) == 0) return;
        if (d.GetData(DataFormats.UnicodeText) is not string text || string.IsNullOrWhiteSpace(text) || text == ours) return;
        ours = null;
        if (Cleans() && LinkCleaner.Clean(text) is { } clean) { Write(clean); Add(clean); OnCleaned(); }
        else Add(text);
        Changed();
    }

    private void Add(string text)
    {
        if (text.Length > 20_000) text = text[..20_000];
        Items.RemoveAll(i => i.Text == text);
        Items.Insert(0, new(Guid.NewGuid(), text));
        if (Items.Count > 24) Items.RemoveRange(24, Items.Count - 24);
    }

    public void Copy(Item i) { if (Write(i.Text)) Add(i.Text); }
    public void Remove(Item i) => Items.Remove(i);

    public bool Write(string text)
    {
        try { ours = text; Clipboard.SetDataObject(text, true); return true; }
        catch (ExternalException) { return false; }
    }
    public void SetPreview(params string[] texts) { foreach (var t in texts.Reverse()) Add(t); }
}

/// <summary>Samples only while its page is on screen.</summary>
public sealed class MonitorService
{
    public readonly record struct Sample(double Cpu, double Gpu, double Memory, double Down, double Up);
    public List<Sample> Samples { get; } = [];
    public ulong MemoryUsed { get; private set; }
    public ulong MemoryTotal { get; private set; } = 1;
    public long DiskFree { get; private set; }
    public long DiskTotal { get; private set; } = 1;
    public int? BatteryHealth { get; private set; }
    public Sample Last => Samples.Count > 0 ? Samples[^1] : default;
    public static string Uptime
    {
        get { var t = TimeSpan.FromMilliseconds(Environment.TickCount64); return t.TotalDays >= 1 ? ArabicText.Days((int)t.TotalDays) : ArabicText.Duration((int)t.TotalMinutes); }
    }
    public Action Changed = () => { };

    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private (long Idle, long Total)? cpu;
    private (long Down, long Up, DateTime At)? net;
    private nint query, counter;
    private bool isPreview;

    public MonitorService() => timer.Tick += (_, _) => { Take(); Changed(); };

    public void SetRunning(bool on)
    {
        if (on == timer.IsEnabled || isPreview) return;
        if (!on)
        {
            timer.Stop();
            cpu = null; net = null;
            if (query != 0) { PdhCloseQuery(query); query = 0; }
            return;
        }
        ReadSlow();
        if (PdhOpenQuery(null, 0, out query) == 0 && PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage", 0, out counter) != 0) { PdhCloseQuery(query); query = 0; }
        Take();
        timer.Start();
    }

    private void Take()
    {
        double busy = 0, down = 0, up = 0;
        if (Native.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            // Kernel time includes the idle time.
            var total = kernel + user;
            if (cpu is { } c && total > c.Total) busy = 1 - (double)(idle - c.Idle) / (total - c.Total);
            cpu = (idle, total);
        }
        long d = 0, u = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel || n.OperationalStatus != OperationalStatus.Up) continue;
            var s = n.GetIPStatistics();
            // A virtual switch repeats the traffic of the real card.
            if (n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("Filter", StringComparison.OrdinalIgnoreCase)) continue;
            d += s.BytesReceived; u += s.BytesSent;
        }
        var now = DateTime.UtcNow;
        if (net is { } o && d >= o.Down && u >= o.Up)
        {
            var dt = Math.Max(0.1, (now - o.At).TotalSeconds);
            down = (d - o.Down) / dt; up = (u - o.Up) / dt;
        }
        net = (d, u, now);
        var m = new Native.MEMORYSTATUSEX { Length = (uint)Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        if (Native.GlobalMemoryStatusEx(ref m)) { MemoryTotal = Math.Max(1, m.Total); MemoryUsed = m.Total - m.Free; }
        Samples.Add(new(Math.Clamp(busy, 0, 1), ReadGpu(), (double)MemoryUsed / MemoryTotal, down, up));
        if (Samples.Count > 40) Samples.RemoveAt(0);
    }

    /// <summary>The 3D engines of all programs together, as the Task Manager counts them.</summary>
    private unsafe double ReadGpu()
    {
        if (query == 0 || PdhCollectQueryData(query) != 0) return 0;
        int size = 0;
        if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out var n, null) != unchecked((int)0x800007D2) || size == 0) return 0;
        var buffer = new byte[size];
        fixed (byte* p = buffer)
        {
            if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out n, p) != 0) return 0;
            double sum = 0;
            for (var i = 0; i < n; i++) { var item = ((CounterItem*)p)[i]; if (item.Status is 0 or 1) sum += item.Value; }
            return Math.Clamp(sum / 100, 0, 1);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct CounterItem { public nint Name; public int Status; public double Value; }
    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)] private static extern int PdhOpenQuery(string? source, nint data, out nint query);
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)] private static extern int PdhAddEnglishCounter(nint q, string path, nint data, out nint counter);
    [DllImport("pdh.dll")] private static extern int PdhCollectQueryData(nint q);
    [DllImport("pdh.dll")] private static extern int PdhCloseQuery(nint q);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")] private static extern unsafe int PdhGetFormattedCounterArray(nint c, uint format, ref int size, out int count, byte* items);

    private void ReadSlow()
    {
        try
        {
            var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            DiskFree = disk.AvailableFreeSpace; DiskTotal = Math.Max(1, disk.TotalSize);
            var b = Windows.Devices.Power.Battery.AggregateBattery.GetReport();
            BatteryHealth = b.DesignCapacityInMilliwattHours is > 0 and { } design && b.FullChargeCapacityInMilliwattHours is > 0 and { } full ? Math.Min(100, (int)Math.Round(100.0 * full / design)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException) { }
    }

    public void SetPreview()
    {
        isPreview = true;
        for (var i = 0; i < 40; i++)
        {
            var x = i / 5.0;
            Samples.Add(new(0.45 + 0.25 * Math.Sin(x), 0.3 + 0.12 * Math.Cos(x * 1.7), 0.62, 900_000 * Math.Max(0, Math.Sin(x * 1.3)), 60_000 * Math.Abs(Math.Cos(x))));
        }
        MemoryTotal = 32UL << 30; MemoryUsed = (ulong)(MemoryTotal * 0.62); DiskFree = 212_000_000_000; DiskTotal = 512_000_000_000; BatteryHealth = 91;
    }
}

public sealed class KeepAwake
{
    public bool IsOn { get; private set; }
    public DateTimeOffset? Until { get; private set; }
    public Action Changed = () => { };
    private readonly DispatcherTimer timer = new();
    public KeepAwake() => timer.Tick += (_, _) => { Stop(); Changed(); };

    public void Start(int? minutes)
    {
        Stop();
        // Continuous, system and display. It belongs to this thread and ends with it.
        if (Native.SetThreadExecutionState(0x80000003) == 0) return;
        IsOn = true;
        if (minutes is not { } m) return;
        Until = DateTimeOffset.Now.AddMinutes(m);
        timer.Interval = TimeSpan.FromMinutes(m);
        timer.Start();
    }

    public void Stop()
    {
        timer.Stop();
        if (IsOn) Native.SetThreadExecutionState(0x80000000);
        IsOn = false;
        Until = null;
    }
}

/// <summary>Tells when a file has finished arriving in Downloads, from a browser or from Nearby sharing.</summary>
public sealed class DownloadWatcher
{
    public Action<string> OnArrival = _ => { };
    private FileSystemWatcher? watcher;
    private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    private readonly HashSet<string> told = [];
    private static readonly string[] Unfinished = [".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload"];

    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, [MarshalAs(UnmanagedType.LPWStr)] out string path);
    public static string Folder => SHGetKnownFolderPath(new("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out var p) >= 0 ? p : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public void SetRunning(bool on)
    {
        watcher?.Dispose();
        watcher = null;
        if (!on || !Directory.Exists(Folder)) return;
        watcher = new FileSystemWatcher(Folder) { NotifyFilter = NotifyFilters.FileName };
        watcher.Created += (_, e) => ui.BeginInvoke(() => Wait(e.FullPath));
        watcher.Renamed += (_, e) => ui.BeginInvoke(() => Wait(e.FullPath));
        watcher.EnableRaisingEvents = true;
    }

    private async void Wait(string path)
    {
        var name = Path.GetFileName(path);
        if (name.StartsWith('.') || name.StartsWith('~') || Unfinished.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) || !told.Add(path)) return;
        // Finished when nothing is writing to it any more.
        for (long last = -1, i = 0; i < 600; i++)
        {
            await Task.Delay(700);
            var f = new FileInfo(path);
            if (!f.Exists) break;
            if (f.Length > 0 && f.Length == last && IsFree(path)) { OnArrival(path); break; }
            last = f.Length;
        }
        told.Remove(path);
    }

    private static bool IsFree(string path)
    {
        try { using var s = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
