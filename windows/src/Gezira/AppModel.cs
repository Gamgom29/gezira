using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Threading;

namespace Gezira;

public enum Tab { Home, Prayer, Calendar, Media, Focus, Files, Clipboard, Camera, Games, Monitor, Tools }
public enum MediaPage { Music, Radio, Youtube }
public enum FocusMode { Pomodoro, Timer, Stopwatch }
public enum Presentation { Idle, Live, Alert, Open }
public enum SettingsPage { General, Connections, Clock, Worship, Habits, History, Companion, Youtube }

public static class TabInfo
{
    public static string Title(this Tab t) => t switch
    {
        Tab.Home => "يومي", Tab.Prayer => "الصلاة", Tab.Calendar => "الكالندر", Tab.Camera => "كاميرا", Tab.Games => "ألعاب", Tab.Media => "ميوزك", Tab.Focus => "تركيز",
        Tab.Files => "ملفات", Tab.Clipboard => "اللي نسخته", Tab.Monitor => "الجهاز", _ => "أدوات",
    };
    /// <summary>The word at the top that leads here.</summary>
    public static Tab Word(this Tab t) => t switch { Tab.Clipboard => Tab.Files, Tab.Monitor => Tab.Tools, _ => t };
    public static string Title(this MediaPage p) => p switch { MediaPage.Music => "ميوزك", MediaPage.Radio => "إذاعة القرآن الكريم", _ => "يوتيوب" };
    public static string Symbol(this MediaPage p) => p switch { MediaPage.Music => "music.note", MediaPage.Radio => "dot.radiowaves.left.and.right", _ => "play.rectangle.fill" };
    public static string Title(this FocusMode m) => m switch { FocusMode.Pomodoro => "بومودورو", FocusMode.Timer => "تايمر", _ => "ساعة إيقاف" };
    public static string Symbol(this Prayer p) => p switch
    {
        Prayer.Fajr => "sun.haze.fill", Prayer.Sunrise => "sunrise.fill", Prayer.Dhuhr => "sun.max.fill", Prayer.Asr => "sun.min.fill", Prayer.Maghrib => "sunset.fill", _ => "moon.stars.fill",
    };
    public static string Symbol(this FastPhase p) => p == FastPhase.Fasting ? "fork.knife" : "moon.fill";
    public static string Title(this FastPhase p) => p == FastPhase.Fasting ? "فاضل على الفطار" : "فاضل على نهاية السحور";
}

/// <summary>The verse and hadith of the day, the words at iftar, or a set of adhkar.</summary>
public readonly record struct ReadingPage(DhikrSet? Set, bool IsIftar = false)
{
    public static readonly ReadingPage Daily = new(null), Iftar = new(null, true);
    public string Title => IsIftar ? "عند الإفطار" : Set?.Name() ?? "آية وحديث";
    /// <summary>The one about iftar is there in Ramadan only.</summary>
    public static ReadingPage[] All(bool ramadan) => [Daily, .. ramadan ? [Iftar] : Array.Empty<ReadingPage>(), .. Enum.GetValues<DhikrSet>().Select(s => new ReadingPage(s))];
}

public sealed record IslandAlert(string Symbol, string Title, string Detail = "")
{
    public Guid Id { get; } = Guid.NewGuid();
    public string? DetailSymbol { get; init; }
    /// <summary>Null follows the sky.</summary>
    public uint? Color { get; init; }
    public Motion? Motion { get; init; }
    public bool Sound { get; init; } = true;
}

public sealed record TaskDraft(int Start, int End);

public sealed partial class AppModel
{
    public const uint Good = 0x5FD08A, Bad = 0xFF6B62, Pink = 0xFF8AA0, Blue = 0x3E8BFF;

    // The island
    public Size Notch = new(185, 30);
    /// <summary>Another app's window reaches under the closed island.</summary>
    public bool HasWindowBelow;
    public bool IsTucked => HasWindowBelow && Prefs.Tucks;
    public Size Screen = new(1920, 1080);
    public bool IsOpen { get; private set; }
    public bool IsPinned { get; set; }
    public bool IsDropTargeted { get; set; }
    private Tab tab;
    public Tab Tab { get => tab; set { if (tab == value) return; tab = value; VisibilityChanged(); } }
    private MediaPage media;
    public MediaPage Media { get => media; set { if (media == value) return; media = value; VisibilityChanged(); } }
    public FocusMode FocusMode { get; set; }
    /// <summary>The week's charts instead of today, on the first page.</summary>
    public bool ShowsWeek { get; set; }
    public ReadingPage? Reading { get; set; }
    /// <summary>Where the user is dragging the sun, 0 to 1 along the line.</summary>
    public double? Scrub { get; set; }
    /// <summary>The time picked on the line for a new task.</summary>
    public TaskDraft? Draft { get; set; }
    /// <summary>Goes up when the task field should take the keyboard.</summary>
    public int WantsTaskField { get; set; }
    public IslandAlert? Alert { get; private set; }

    // Time
    public DateTimeOffset Now { get; private set; }
    public PrayerSchedule Schedule { get; private set; }
    public Horizon Horizon { get; private set; }
    public bool IsCalling { get; private set; }
    /// <summary>Now to the minute, which is enough for the sky.</summary>
    public DateTimeOffset SunTime { get; private set; }
    public string Today => DayKey.Of(Now);
    public int MinuteOfDay => Minute(Now);
    /// <summary>What Ramadan is waiting for now; null in the rest of the year.</summary>
    public Fast? Fast => Prefs.Ramadan ? Fast.At(Now, Schedule) : null;
    /// <summary>Today is a day of Ramadan, and which.</summary>
    public int? RamadanDay => Prefs.Ramadan && Schedule.Today.Hijri.IsRamadan ? Schedule.Today.Hijri.Day : null;

    // Focus
    public Pomodoro Pomodoro { get; }
    public Countdown Countdown { get; } = new(10 * 60);
    public Stopwatch Stopwatch { get; } = new();

    // Saved data. Changed through `Edit` and `Set`, which save.
    public Records Records { get; }
    public Preferences Prefs { get; }
    public int TasbeehIndex { get; private set; }
    public int TasbeehCount { get; private set; }

    // Services
    public MusicService Music { get; } = new();
    public RadioService Radio { get; } = new();
    public YouTubeService Youtube { get; } = new();
    public BatteryService Battery { get; } = new();
    public HeadphoneService Headphones { get; } = new();
    public ClipboardService Clips { get; } = new();
    public MonitorService Monitor { get; } = new();
    public KeepAwake KeepAwake { get; } = new();
    public CalendarService Calendar { get; } = new();
    public CameraService Camera { get; } = new();
    public GameCenter Games { get; } = new();
    public DownloadWatcher Downloads { get; } = new();
    public bool IsMicMuted { get; private set; }
    /// <summary>Windows refused the shortcut, because another program has it.</summary>
    public bool ShortcutFailed { get; set; }

    public Action RequestClose = () => { };
    public Action<SettingsPage> OpenSettings = _ => { };
    public Func<Shortcut, bool> SetShortcut = _ => true;
    /// <summary>Raised soon after anything changed, once for many changes together.</summary>
    public event Action? Updated;

    private readonly bool persists;
    private readonly JsonFile<Records> recordsFile = new(Path.Combine(Log.Folder, "records.json"));
    private readonly JsonFile<Preferences> prefsFile = new(Path.Combine(Log.Folder, "preferences.json"));
    private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer heartbeat = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) }, saver = new() { Interval = TimeSpan.FromMilliseconds(400) }, alertTimer = new();
    private readonly Bridge.Server bridge;
    private bool notifying;
    private readonly HashSet<Guid> announcedTasks = [];
    private readonly HashSet<string> announcedEvents = [];
    private DateTimeOffset? announcedSuhoor;
    private DateTimeOffset nextCompanion = DateTimeOffset.MaxValue;
    private int phrase = Random.Shared.Next(Companion.Phrases.Length);

    /// <summary>With `persists` off everything stays in memory, for previews.</summary>
    public AppModel(DateTimeOffset now, bool persists)
    {
        this.persists = persists;
        Prefs = persists ? prefsFile.Load() : new();
        Records = persists ? recordsFile.Load() : new();
        Now = SunTime = now;
        Schedule = new(now, City, Prefs.HijriShift);
        Horizon = new(now, Schedule);
        IsCalling = Schedule.IsCalling(now);
        Pomodoro = new(Prefs.Focus);
        bridge = new(Answer);
        Radio.Volume = Prefs.RadioVolume;
        Radio.Select(Array.Find(Station.All, s => s.Id == Prefs.Station) ?? Station.All[0], false);
        Camera.IsDisabled = !persists;
        Camera.OnPhoto = p => AddFiles([p]);
        Games.OnScore = (game, score) => Edit(r =>
        {
            // Fewer tries are better in the memory game.
            var key = game.ToString().ToLowerInvariant();
            if (!r.GameBest.TryGetValue(key, out var old) || (game == GameKind.Memory ? score < old : score > old)) r.GameBest[key] = score;
        });
        foreach (var service in new Action<Action>[] { a => Music.Changed = a, a => Radio.Changed = a, a => Youtube.Changed = a, a => Clips.Changed = a, a => Monitor.Changed = a, a => KeepAwake.Changed = a, a => Calendar.Changed = a, a => Camera.Changed = a, a => Games.Changed = a }) service(Notify);
        saver.Tick += (_, _) => SaveNow();
        alertTimer.Tick += (_, _) => { alertTimer.Stop(); Alert = null; Notify(); };
        heartbeat.Tick += (_, _) => { Tick(DateTimeOffset.Now); Notify(); };
    }

    public void Start()
    {
        // Only one thing plays at a time.
        Radio.WillPlay = () => { if (Music.IsPlaying) Music.Pause(); };
        Music.OnPlaying = () => { if (Radio.IsOn) Radio.Stop(); };
        Music.Start();
        Battery.OnPlug = p => { if (Prefs.BatteryAlerts) Show(new("bolt.fill", "بيشحن", $"{p}%") { Color = Good, Sound = false }, 4); };
        Battery.OnLow = p => { if (Prefs.BatteryAlerts) Show(new("battery.25percent", "بطارية ضعيفة", $"{p}%") { Color = Bad }); };
        Battery.Read(false);
        Headphones.IsEnabled = () => Prefs.HeadphoneAlerts;
        Headphones.Read();
        Clips.Cleans = () => Prefs.CleansLinks;
        Clips.OnCleaned = () => Show(new("link", "الرابط اتنضف") { DetailSymbol = "sparkles", Color = Good, Sound = false }, 3);
        Clips.IsRunning = Prefs.KeepsClipboard;
        Downloads.OnArrival = p => { AddFiles([p]); Show(new("tray.and.arrow.down.fill", "وصل: " + Path.GetFileName(p)) { DetailSymbol = "checkmark.circle.fill", Color = Blue }); };
        Downloads.SetRunning(Prefs.DownloadAlerts);
        Calendar.Load(Prefs.Calendars, true);
        ShortcutFailed = !SetShortcut(Prefs.Shortcut);
        bridge.SetRunning(Prefs.Mcp);
        ScheduleCompanion();
        heartbeat.Start();
    }

    public void Stop() { heartbeat.Stop(); SaveNow(); bridge.SetRunning(false); KeepAwake.Stop(); Radio.Stop(); }

    public void Notify()
    {
        if (notifying) return;
        notifying = true;
        ui.BeginInvoke(DispatcherPriority.Render, () => { notifying = false; Updated?.Invoke(); });
    }

    // The clock

    public void Tick(DateTimeOffset date)
    {
        var previous = Now;
        Now = date;
        if (TimeZoneInfo.ConvertTime(previous, City.TimeZone).Date != TimeZoneInfo.ConvertTime(date, City.TimeZone).Date) Schedule = new(date, City, Prefs.HijriShift);
        MoveSun();
        if (persists)
        {
            Battery.Read();
            Headphones.Read();
            if (IsOpen && tab == Tab.Media) Music.ReadVolume();
            Calendar.Load(Prefs.Calendars);
        }

        if (Countdown.FinishIfDue(date)) Show(new("timer", "الوقت خلص", Core.Countdown.Format(Countdown.Duration)));
        if (Pomodoro.Tick(Prefs.Focus, date) is { } e)
        {
            if (e.Kind != FocusEventKind.BreakFinished) LogFocus(e.Minutes);
            var length = Core.Countdown.Format(Pomodoro.Countdown.Duration);
            Show(e.Kind switch
            {
                FocusEventKind.WorkFinished => new("cup.and.saucer.fill", "خد استراحة", length),
                FocusEventKind.BreakFinished => new("timer", "يلا نركّز", length),
                _ => new("checkmark.seal.fill", "خلّصت كل الجلسات", $"{Records.FocusLog.GetValueOrDefault(Today)?.Minutes ?? 0} د") { Color = Good },
            });
        }
        if (Prefs.TaskAlerts)
            foreach (var t in Records.Tasks.Where(t => !t.IsDone && t.Day == Today && t.Start == MinuteOfDay && announcedTasks.Add(t.Id)).ToList())
                Show(new("checklist", "دلوقتي: " + t.Title, ArabicText.TimeRange(t) ?? "") { Color = Pink });
        if (Prefs.EventAlerts)
        {
            Calendar.RefreshUpcoming(date);
            if (Calendar.Upcoming.FirstOrDefault(x => (x.Start - date).TotalSeconds is >= 0 and <= 600 && !announcedEvents.Contains(x.Info.Id)) is { } x)
            {
                announcedEvents.Add(x.Info.Id);
                var minutes = (int)Math.Ceiling((x.Start - date).TotalMinutes);
                Show(new("calendar", x.Title, minutes < 1 ? "دلوقتي" : "بعد " + ArabicText.Duration(minutes)) { Color = Blue }, 12);
            }
        }
        if (Prefs.PrayerAlerts && Schedule.JustStarted(previous, date) is { } p)
            Show(new(p.Prayer.Symbol(), "حان وقت " + (p.Prayer == Prayer.Maghrib && RamadanDay is not null ? "الفطار" : p.Name), Clock(p.Date)), 20);
        // Also when the computer wakes up inside these minutes.
        if (Prefs.PrayerAlerts && Fast is { Phase: FastPhase.Suhoor } f && f.Remaining(date) <= 45 * 60 && announcedSuhoor != f.End)
        {
            announcedSuhoor = f.End;
            Show(new(f.Phase.Symbol(), "وقت السحور", "فاضل " + f.RemainingText(date)), 20);
        }
        if (date >= nextCompanion)
        {
            if (Alert is null && !IsOpen) ShowCompanion();
            ScheduleCompanion();
        }
    }

    private void MoveSun()
    {
        Horizon = new(Now, Schedule);
        IsCalling = Schedule.IsCalling(Now);
        SunTime = DateTimeOffset.FromUnixTimeSeconds(Now.ToUnixTimeSeconds() / 60 * 60);
    }

    public static int Minute(DateTimeOffset d) => (int)d.LocalDateTime.TimeOfDay.TotalMinutes;

    private void LogFocus(int minutes) => Edit(r =>
    {
        if (!r.FocusLog.TryGetValue(Today, out var d)) r.FocusLog[Today] = d = new();
        d.Minutes += minutes; d.Sessions++;
    });

    // The companion

    private void ScheduleCompanion() => nextCompanion = Prefs.Companion.IsEnabled ? Now.AddMinutes(Math.Max(1, Prefs.Companion.Minutes)) : DateTimeOffset.MaxValue;

    public void ShowCompanion()
    {
        var c = Prefs.Companion;
        var text = Companion.Phrases[phrase++ % Companion.Phrases.Length];
        if (persists && MinuteOfDay / 60 is >= 5 and < 11 && Prefs.Greeted != Today) { text = "صباح الخير"; Set(p => p.Greeted = Today); }
        Show(new(c.Symbol, text) { Color = c.Color, Motion = c.Motion, Sound = false }, 6);
    }

    // Alerts

    public void Show(IslandAlert a, double seconds = 8)
    {
        Alert = a;
        if (a.Sound && persists) Chime();
        alertTimer.Stop();
        alertTimer.Interval = TimeSpan.FromSeconds(seconds);
        alertTimer.Start();
        Notify();
    }
    public void HideAlert() { Alert = null; alertTimer.Stop(); Notify(); }

    private static void Chime()
    {
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Windows Notify Calendar.wav");
        try { if (File.Exists(file)) new System.Media.SoundPlayer(file).Play(); else System.Media.SystemSounds.Asterisk.Play(); }
        catch (Exception e) when (e is InvalidOperationException or IOException or TimeoutException) { }
    }

    // Opening and closing

    public void Opened()
    {
        // The pointer must never switch the camera on by itself.
        if (tab == Tab.Camera) tab = Tab.Home;
        PruneFiles();
        Music.Refresh();
        IsMicMuted = Audio.IsMicMuted;
        IsOpen = true;
        VisibilityChanged();
        Notify();
    }

    public void Closed()
    {
        IsOpen = IsPinned = IsDropTargeted = false;
        Draft = null; Scrub = null;
        if (Reading == ReadingPage.Daily) Reading = null;
        VisibilityChanged();
        Notify();
    }

    private void VisibilityChanged()
    {
        Monitor.SetRunning(IsOpen && tab == Tab.Monitor);
        Camera.SetRunning(IsOpen && tab == Tab.Camera);
        if (!IsOpen || tab != Tab.Games) Games.Pause();
        if (IsOpen && tab == Tab.Media && media == MediaPage.Youtube) Youtube.LoadHome(Prefs.Channels);
        Notify();
    }

    public void Watch(string url) { Youtube.Open(url); IsPinned = true; }
    public void Read(ReadingPage page) { ShowsWeek = false; Reading = page; Tab = Tab.Home; Notify(); }
    public void SetPreview(bool open) => IsOpen = open;

    // Focus

    public void TogglePomodoro() { Tick(DateTimeOffset.Now); Pomodoro.Toggle(Now); }
    public void ToggleTimer() { Tick(DateTimeOffset.Now); Countdown.Toggle(Now); }
    public void ToggleStopwatch() { Tick(DateTimeOffset.Now); Stopwatch.Toggle(Now); }

    /// <summary>What the closed island counts, and whether it is moving.</summary>
    public (string Text, bool Running)? LiveTime
    {
        get
        {
            if (Pomodoro.Countdown.IsActive) return (Core.Countdown.Format(Pomodoro.Countdown.Remaining(Now)), Pomodoro.Countdown.IsRunning);
            if (Countdown.IsActive) return (Core.Countdown.Format(Countdown.Remaining(Now)), Countdown.IsRunning);
            if (Stopwatch.IsRunning) return (Core.Countdown.Format(Math.Floor(Stopwatch.Elapsed(Now))), true);
            return LastHourOfFast is { } f ? (Core.Countdown.Format(f.Remaining(Now)), true) : null;
        }
    }

    /// <summary>The hour before iftar and before the end of suhoor shows in the closed island, unless something else is counting there.</summary>
    public Fast? LastHourOfFast => !Pomodoro.Countdown.IsActive && !Countdown.IsActive && !Stopwatch.IsRunning && Fast is { } f && f.Remaining(Now) < 3600 ? f : null;

    public Hadith HadithOfTheDay => Readings.All.HadithOn(Now, RamadanDay);
    /// <summary>The half hour from Maghrib in Ramadan.</summary>
    public bool IsIftarTime => RamadanDay is not null && (Now - Schedule.Today[Prayer.Maghrib]).TotalSeconds is >= 0 and < 1800;

    // Tasks and tasbeeh

    /// <summary>The new task's id, or null for an empty title.</summary>
    public Guid? AddTask(string title, int? start, int? end, string? day = null)
    {
        var t = title.Trim();
        if (t.Length == 0) return null;
        var n = new TaskItem(t, day ?? Today, start, end);
        Edit(r => r.Tasks.Add(n));
        return n.Id;
    }

    /// <summary>The day's own tasks, with the late ones when the day is today.</summary>
    public List<TaskItem> AllTasks(string day) => day == Today ? Records.TasksFor(day) : [.. Records.Tasks.Where(t => t.Day == day).OrderBy(t => t.Start ?? 9999)];

    public void ToggleTask(Guid id) => Edit(r =>
    {
        if (r.Tasks.Find(t => t.Id == id) is not { } t) return;
        t.IsDone = !t.IsDone;
        // A task carried over counts on the day it gets done.
        if (t.IsDone && string.CompareOrdinal(t.Day, Today) < 0) t.Day = Today;
    });
    public void RemoveTask(Guid id) => Edit(r => r.Tasks.RemoveAll(t => t.Id == id));

    public List<Dhikr> Adhkar => [.. Records.Adhkar.Where(d => d.IsEnabled)];
    public Dhikr? Dhikr => Adhkar is { Count: > 0 } a ? a[TasbeehIndex % a.Count] : null;

    public void Tasbeeh()
    {
        if (Dhikr is not { } d) return;
        TasbeehCount++;
        Edit(r => r.TasbeehLog[Today] = r.TasbeehLog.GetValueOrDefault(Today) + 1);
        if (TasbeehCount >= d.Count) NextDhikr();
    }
    public void NextDhikr() { TasbeehCount = 0; TasbeehIndex = Adhkar.Count == 0 ? 0 : (TasbeehIndex + 1) % Adhkar.Count; Notify(); }
    public void RestartTasbeeh() { TasbeehCount = TasbeehIndex = 0; Notify(); }

    // The adhkar of the day

    public string DhikrKey(DhikrSet set) => set.Key(Now, Schedule.Today);
    public bool IsSaid(DhikrSet set) => Records.NextDhikr(DhikrKey(set), Readings.All[set], Today) is null || set != DhikrSet.Prayer && Records.IsDone(set.Id(), Today);
    public DhikrSet? DueAdhkar => DhikrSets.Due(Now, Schedule.Today, IsSaid);

    /// <summary>Finishing the morning's or evening's also ticks it on the prayer page.</summary>
    public void Say(DhikrSet set, int index) => Edit(r =>
    {
        var key = DhikrKey(set);
        var all = Readings.All[set];
        r.SayDhikr(key, index, all, Today);
        if (set != DhikrSet.Prayer && r.NextDhikr(key, all, Today) is null && r.Extras.Exists(e => e.Id == set.Id()) && !r.IsDone(set.Id(), Today)) r.ToggleWorship(set.Id(), Today);
    });

    // Files

    public void AddFiles(IEnumerable<string> paths) => Set(p => { foreach (var f in paths) if (!p.Files.Contains(f, StringComparer.OrdinalIgnoreCase)) p.Files.Add(f); });
    public void RemoveFile(string path) => Set(p => p.Files.Remove(path));
    public void ClearFiles() => Set(p => p.Files.Clear());
    /// <summary>Drops entries whose file was moved or deleted since they were added.</summary>
    public void PruneFiles() { if (persists && Prefs.Files.Exists(f => !Path.Exists(f))) Set(p => p.Files.RemoveAll(f => !Path.Exists(f))); }

    // Settings

    public City City => City.Find(Prefs.CityId);

    public void Edit(Action<Records> change) { change(Records); SaveSoon(); Notify(); }

    /// <summary>Changes the settings and does what follows from the change.</summary>
    public void Set(Action<Preferences> change)
    {
        var old = Prefs with { Companion = Prefs.Companion with { }, Focus = Prefs.Focus with { }, Shortcut = Prefs.Shortcut with { }, Calendars = [.. Prefs.Calendars], Channels = [.. Prefs.Channels] };
        change(Prefs);
        SaveSoon();
        if (Prefs.CityId != old.CityId || Prefs.HijriShift != old.HijriShift) { Schedule = new(Now, City, Prefs.HijriShift); MoveSun(); }
        if (Prefs.Companion.IsEnabled != old.Companion.IsEnabled || Prefs.Companion.Minutes != old.Companion.Minutes) ScheduleCompanion();
        if (Prefs.Focus.Work != old.Focus.Work && !Pomodoro.Countdown.IsActive) Pomodoro.SetWork(Prefs.Focus.Work);
        if (persists)
        {
            if (Prefs.Shortcut != old.Shortcut) ShortcutFailed = !SetShortcut(Prefs.Shortcut);
            if (Prefs.Mcp != old.Mcp) bridge.SetRunning(Prefs.Mcp);
            if (Prefs.KeepsClipboard != old.KeepsClipboard) { Clips.IsRunning = Prefs.KeepsClipboard; if (!Prefs.KeepsClipboard) Clips.Items.Clear(); }
            if (Prefs.DownloadAlerts != old.DownloadAlerts) Downloads.SetRunning(Prefs.DownloadAlerts);
            if (!Prefs.Calendars.SequenceEqual(old.Calendars)) Calendar.Load(Prefs.Calendars, true);
        }
        Notify();
    }

    private void SaveSoon() { if (persists) { saver.Stop(); saver.Start(); } }
    public void SaveNow() { saver.Stop(); if (!persists) return; recordsFile.Save(Records); prefsFile.Save(Prefs); }

    public void ToggleMic()
    {
        if (Audio.ToggleMicMute() is { } muted) IsMicMuted = muted;
        else Show(new("mic.slash.fill", "مش لاقي مايك") { Sound = false }, 3);
    }

    // Words

    public string Clock(DateTimeOffset d, bool suffix = true) => ArabicText.Clock((int)TimeZoneInfo.ConvertTime(d, City.TimeZone).TimeOfDay.TotalMinutes, suffix);
    public PrayerMoment Next => Schedule.Next(Now);
    public string TimeToNext => "بعد " + ArabicText.Duration((int)Math.Ceiling((Next.Date - Now).TotalMinutes));
    public HijriDay Hijri(DateTime d) => HijriDay.Of(d, Prefs.HijriShift);

    // Sizes

    public const double Flare = 12;

    public Presentation Presentation => IsOpen ? Presentation.Open : Alert is not null ? Presentation.Alert
        : LiveTime is not null || Music.IsPlaying || Radio.IsOn || Headphones.IsFresh ? Presentation.Live : Presentation.Idle;

    public Size OpenSize
    {
        get
        {
            // One width, so the words at the top never move.
            var w = Math.Min(Screen.Width - 80, 1040);
            return tab switch
            {
                Tab.Camera => new(w, Notch.Height + 372),
                Tab.Media when media == MediaPage.Youtube => new(Math.Min(Math.Max(w, Prefs.YoutubeWidth), Screen.Width - 80), Math.Min(Math.Max(400, Prefs.YoutubeHeight), Screen.Height - 150)),
                _ => new(w, Notch.Height + 292),
            };
        }
    }

    /// <summary>Changes when the user goes to another page, not when time passes.</summary>
    public string Page => $"{tab} {media} {FocusMode} {ShowsWeek} {Reading is null} {Horizon.IsNight} {Radio.IsOn} {Music.Current is null}";

    /// <summary>The island itself, without the flares that blend it into the screen's edge.</summary>
    public Size IslandSize => Presentation switch
    {
        Presentation.Idle or Presentation.Live when IsTucked => new(Notch.Width, 3),
        Presentation.Idle => new(Notch.Width, Prefs.Slim ? 7 : Notch.Height),
        Presentation.Live => new(Notch.Width + (LiveTime is { } t ? t.Text.Length > 5 ? 64 : 40 : 10), Notch.Height),
        Presentation.Alert => new(AlertWidth, Notch.Height),
        _ => OpenSize,
    };

    /// <summary>There is no camera in the way here, so an alert is only as wide as its words.</summary>
    private double AlertWidth
    {
        get
        {
            if (Alert is not { } a) return Notch.Width;
            var detail = a.DetailSymbol is not null ? 18 : Width(a.Detail, 13);
            return Math.Clamp(Width(a.Title, 13) + detail + 84, Notch.Width + 20, Math.Min(620, Screen.Width - 80));
        }
    }

    public static double Width(string s, double size, int weight = 600) => s.Length == 0 ? 0 :
        new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.RightToLeft, new Typeface(Ui.Font, FontStyles.Normal, FontWeight.FromOpenTypeWeight(weight), FontStretches.Normal), size, Brushes.White, 1).WidthIncludingTrailingWhitespace;

    // What the AI apps ask for

    private string Answer(McpCommand command, string client)
    {
        var who = client.Length == 0 ? "الـAI" : client;
        Tick(DateTimeOffset.Now);
        try
        {
            switch (command)
            {
                case McpCommand.Day d: return Mcp.Text(Describe(d.Date ?? Today));
                case McpCommand.Add a:
                    var added = new JsonArray();
                    foreach (var t in a.Tasks) added.Add(new JsonObject { ["title"] = t.Title, ["date"] = t.Day ?? Today, ["id"] = AddTask(t.Title, t.Start, t.End, t.Day)?.ToString() });
                    Show(new("sparkles", a.Tasks.Count == 1 ? a.Tasks[0].Title : $"{a.Tasks.Count} تاسكات جديدة", who) { Color = Pink, Sound = false });
                    return Mcp.Text(new JsonObject { ["added"] = added });
                case McpCommand.SetDone s:
                    var task = Records.Tasks.Find(t => t.Id == s.Id) ?? throw new McpFailure("There is no task with this id. Call get_day for the current ones.");
                    if (task.IsDone != s.Done) ToggleTask(task.Id);
                    return Mcp.Text(new JsonObject { ["title"] = task.Title, ["done"] = s.Done });
                case McpCommand.StartFocus f:
                    if (Pomodoro.Countdown.IsRunning) throw new McpFailure($"A focus session is already running, with {Core.Countdown.Format(Pomodoro.Countdown.Remaining(Now))} left.");
                    Pomodoro.Reset(Prefs.Focus);
                    if (f.Minutes is { } m) Pomodoro.SetWork(m);
                    Pomodoro.Toggle(Now);
                    return Mcp.Text(new JsonObject { ["minutes"] = (int)(Pomodoro.Countdown.Duration / 60) });
                case McpCommand.StopFocus:
                    var was = Pomodoro.Countdown.IsActive;
                    if (was) Pomodoro.Reset(Prefs.Focus);
                    return Mcp.Text(new JsonObject { ["stopped"] = was });
                case McpCommand.Alert x:
                    Show(new("sparkles", x.Text, who), 12);
                    return Mcp.Text(new JsonObject { ["shown"] = true });
                default: throw new McpFailure("Unknown.");
            }
        }
        finally { Notify(); }
    }

    private JsonObject Describe(string day)
    {
        var prayers = new PrayerDay(new(DayKey.Date(day)!.Value), City, Prefs.HijriShift);
        static string T(int m) => $"{m / 60 % 24:00}:{m % 60:00}";
        // On this computer's clock, like the tasks, also when the city is somewhere else.
        static string D(DateTimeOffset d) => T(Minute(d));
        var o = new JsonObject
        {
            ["date"] = day, ["today"] = Today, ["now"] = D(Now), ["city"] = City.Name, ["hijri"] = $"{prayers.Hijri.Year:0000}-{prayers.Hijri.Month:00}-{prayers.Hijri.Day:00}",
            ["prayers"] = new JsonArray([.. prayers.Moments.Select(m => new JsonObject { ["name"] = m.Name, ["time"] = D(m.Date) })]),
            ["tasks"] = new JsonArray([.. AllTasks(day).Select(t =>
            {
                var j = new JsonObject { ["id"] = t.Id.ToString(), ["title"] = t.Title, ["done"] = t.IsDone };
                if (t.Day != day) j["late_from"] = t.Day;
                if (t.Start is { } s) j["start"] = T(s);
                if (t.End is { } e) j["end"] = e == 1440 ? "24:00" : T(e);
                return j;
            })]),
        };
        // Only when, never what.
        if (Calendar.Busy(day) is { } busy) o["busy"] = new JsonArray([.. busy.Select(b => new JsonObject { ["start"] = D(b.Start), ["end"] = D(b.End) })]);
        if (day == Today && Pomodoro.Countdown.IsActive)
            o["focus"] = new JsonObject { ["left"] = Core.Countdown.Format(Pomodoro.Countdown.Remaining(Now)), ["running"] = Pomodoro.Countdown.IsRunning, ["break"] = Pomodoro.Phase != FocusPhase.Work };
        return o;
    }
}
