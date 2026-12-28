using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Gezira;

/// <summary>Development aid: GEZIRA_SNAPSHOT=&lt;folder&gt; draws every state with sample data to PNG files and exits. Nothing in it is saved or real.</summary>
public static class Snapshot
{
    private static readonly DateTimeOffset Noon = new(DateTime.Today.AddHours(13).AddMinutes(20));
    private static readonly MusicService.Track Track = new("Spotify", "اسم أغنية للتجربة", "اسم الفنان", 254, 96, true, Noon);
    private static readonly List<LyricLine> Words = Lyrics.Parse("[00:80.0]سطر أول للتجربة\n[00:90.0]سطر تاني للتجربة\n[00:95.0]السطر الشغال دلوقتي\n[01:50.0]سطر جاي بعده\n[02:00.0]وسطر كمان");

    internal static AppModel Sample(Action<AppModel>? change = null)
    {
        var m = new AppModel(Noon, false);
        Fill(m, Noon);
        change?.Invoke(m);
        return m;
    }

    private static void Fill(AppModel m, DateTimeOffset date)
    {
        var days = DayKey.Last(30, date);
        var today = days[^1];
        var r = m.Records;
        r.Tasks.Clear(); r.HabitLog.Clear(); r.WorshipLog.Clear(); r.FocusLog.Clear();
        for (var i = 0; i < days.Length; i++)
        {
            var d = days[i];
            for (var j = 0; j < r.Habits.Count; j++)
                if (i * (j + 3) % 4 != 0) (r.HabitLog.TryGetValue(d, out var l) ? l : r.HabitLog[d] = [])[r.Habits[j].Key] = d == today ? Math.Min(5, r.Habits[j].Target) : r.Habits[j].Target;
            for (var j = 0; j < 5; j++) if (d == today ? j < 2 : (i + j) % 7 != 0) r.ToggleWorship(PrayerInfo.Obligatory[j].RecordId(), d);
            if (i % 3 != 0) { r.ToggleWorship("wird", d); r.ToggleWorship("sunnah.fajr", d); }
            r.FocusLog[d] = new() { Minutes = i * 25 % 150, Sessions = i % 6 };
            if (i % 4 != 0) r.Tasks.Add(new("تاسك", d, isDone: true));
        }
        r.Tasks.AddRange([new("مراجعة التصميم", today, 13 * 60, 14 * 60), new("الجيم", today, 18 * 60, 19 * 60), new("اقرا 10 صفحات", today, 21 * 60, 21 * 60 + 30), new("كلّم المكتب", today)]);
        m.Battery.SetPreview(77, true);
    }

    /// <summary>Moves the model to a time on a day of Ramadan 1448.</summary>
    private static void Ramadan(AppModel m, int day, Func<PrayerDay, DateTimeOffset> time, bool alerts = false)
    {
        var t = time(new PrayerDay(new(new DateTime(2027, 2, 7 + day, 12, 0, 0)), m.City));
        m.Prefs.PrayerAlerts = false;
        Fill(m, t);
        m.Tick(t.AddSeconds(-1));
        m.Prefs.PrayerAlerts = alerts;
        m.Tick(t);
    }

    private static void At(AppModel m, Prayer p, int seconds) { m.Prefs.PrayerAlerts = false; m.Tick(m.Schedule.Today[p].AddSeconds(seconds)); }

    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        // The application makes the addresses of the fonts known.
        Program.NewApp();
        Ui.IsStill = true;
        AppModel Open(Tab tab, Action<AppModel>? f = null) => Sample(m => { m.Tab = tab; f?.Invoke(m); m.SetPreview(true); });
        void Song(AppModel m) => m.Music.SetPreview(Track, Words, [new("a", "Spotify", "اسم أغنية للتجربة", true), new("b", "Google Chrome", "فيديو", false)]);
        void SayAll(AppModel m, DhikrSet s, int n) { for (var i = 0; i < Math.Min(n, Readings.All[s].Length); i++) for (var k = 0; k < Readings.All[s][i].Times; k++) m.Say(s, i); }
        var states = new (string Name, Func<AppModel> Make)[]
        {
            ("live-music", () => Sample(Song)), ("live-radio", () => Sample(m => m.Radio.SetPreview(RadioState.Playing, Station.All[0]))), ("live-timer", () => Sample(m => m.Countdown.Toggle(Noon))),
            ("live-headphones", () => Sample(m => m.Headphones.SetPreview(new("1", "AirPods", 82)))),
            ("alert-prayer", () => Sample(m => m.Show(new("sunset.fill", "حان وقت المغرب", "5:00 م")))), ("alert-task", () => Sample(m => m.Show(new("checklist", "دلوقتي: مراجعة تصميم الريل الجديد", "9:30–10:30 م") { Color = AppModel.Pink }))),
            ("alert-companion", () => Sample(m => m.Show(new("moon.stars.fill", "سبحان الله وبحمده") { Color = 0xFFD466 }))),
            ("idle-noon", () => Sample()), ("idle-maghrib", () => Sample(m => At(m, Prayer.Maghrib, -900))), ("idle-night", () => Sample(m => At(m, Prayer.Isha, 4 * 3600))), ("idle-call", () => Sample(m => At(m, Prayer.Maghrib, 5))), ("idle-slim", () => Sample(m => m.Prefs.Slim = true)), ("idle-tucked", () => Sample(m => m.HasWindowBelow = true)),
            ("home", () => Open(Tab.Home, Song)), ("home-white", () => Open(Tab.Home, m => { m.Prefs.Look = Look.White; Song(m); })), ("home-glass", () => Open(Tab.Home, m => { m.Prefs.Look = Look.Glass; m.Prefs.ClockStyle = ClockStyle.Numbered; })),
            ("home-black", () => Open(Tab.Home, m => m.Prefs.Look = Look.Black)), ("home-call", () => Open(Tab.Home, m => At(m, Prayer.Maghrib, 5))), ("home-night", () => Open(Tab.Home, m => At(m, Prayer.Isha, 3 * 3600))),
            ("home-fajr", () => Open(Tab.Home, m => At(m, Prayer.Fajr, 1500))), ("home-morning", () => Open(Tab.Home, m => At(m, Prayer.Sunrise, 4500))), ("home-asr", () => Open(Tab.Home, m => At(m, Prayer.Asr, 4000))),
            ("home-week", () => Open(Tab.Home, m => m.ShowsWeek = true)), ("home-week-bars", () => Open(Tab.Home, m => { m.ShowsWeek = true; m.Prefs.ChartStyle = ChartStyle.Bars; })), ("home-week-rings", () => Open(Tab.Home, m => { m.ShowsWeek = true; m.Prefs.ChartStyle = ChartStyle.Rings; m.Prefs.Look = Look.White; })),
            ("home-draft", () => Open(Tab.Home, m => m.Draft = new(15 * 60, 16 * 60 + 30))),
            ("read-daily", () => Open(Tab.Home, m => m.Read(ReadingPage.Daily))), ("read-morning", () => Open(Tab.Home, m => { At(m, Prayer.Sunrise, 1800); m.Read(new(DhikrSet.Morning)); SayAll(m, DhikrSet.Morning, 2); })),
            ("read-white", () => Open(Tab.Home, m => { m.Prefs.Look = Look.White; m.Read(new(DhikrSet.Evening)); SayAll(m, DhikrSet.Evening, 4); })), ("read-done", () => Open(Tab.Home, m => { m.Read(new(DhikrSet.Evening)); SayAll(m, DhikrSet.Evening, 99); })),
            ("ramadan", () => Open(Tab.Home, m => Ramadan(m, 9, d => d[Prayer.Asr].AddSeconds(1500)))), ("ramadan-iftar", () => Open(Tab.Home, m => Ramadan(m, 9, d => d[Prayer.Maghrib].AddSeconds(600)))), ("ramadan-suhoor", () => Open(Tab.Home, m => Ramadan(m, 9, d => d[Prayer.Fajr].AddSeconds(-2400)))),
            ("ramadan-prayer", () => Open(Tab.Prayer, m => Ramadan(m, 9, d => d[Prayer.Asr].AddSeconds(1500)))), ("ramadan-read", () => Open(Tab.Home, m => { Ramadan(m, 9, d => d[Prayer.Maghrib].AddSeconds(600)); m.Read(ReadingPage.Iftar); })),
            ("live-iftar", () => Sample(m => Ramadan(m, 9, d => d[Prayer.Maghrib].AddSeconds(-1450)))), ("alert-iftar", () => Sample(m => Ramadan(m, 9, d => d[Prayer.Maghrib], true))),
            ("prayer", () => Open(Tab.Prayer)), ("prayer-white", () => Open(Tab.Prayer, m => m.Prefs.Look = Look.White)),
            ("calendar", () => Open(Tab.Calendar, m => { var e = new CalendarService.Event(new("1", "اجتماع الفريق", Noon.AddHours(2), Noon.AddHours(3), false, new("https://meet.google.com/x")), 0x3E8BFF); m.Calendar.SetPreview(new() { [m.Today] = [e] }, [e]); })), ("calendar-empty", () => Open(Tab.Calendar)),
            ("music", () => Open(Tab.Media, Song)), ("music-white", () => Open(Tab.Media, m => { m.Prefs.Look = Look.White; Song(m); })), ("music-empty", () => Open(Tab.Media)), ("radio", () => Open(Tab.Media, m => { m.Media = MediaPage.Radio; m.Radio.SetPreview(RadioState.Playing, Station.All[1]); })),
            ("youtube", () => Open(Tab.Media, m => { m.Media = MediaPage.Youtube; m.Youtube.SetPreview([.. Enumerable.Range(0, 12).Select(i => new YouTubeService.Item("قرآن", new($"v{i}", i % 2 == 0 ? "عنوان فيديو طويل شوية للتجربة يكمّل على سطرين" : "عنوان قصير", "اسم القناة", Noon)))]); })),
            ("focus", () => Open(Tab.Focus)), ("focus-running", () => Open(Tab.Focus, m => { m.Pomodoro.Toggle(Noon); m.Tick(Noon.AddMinutes(8)); })), ("focus-timer", () => Open(Tab.Focus, m => m.FocusMode = FocusMode.Timer)), ("focus-stopwatch", () => Open(Tab.Focus, m => { m.FocusMode = FocusMode.Stopwatch; m.Stopwatch.Toggle(Noon); m.Tick(Noon.AddMinutes(12)); })),
            ("files", () => Open(Tab.Files, m => m.Prefs.Files.AddRange([Environment.ProcessPath!, Path.GetDirectoryName(Environment.ProcessPath)!]))), ("files-empty", () => Open(Tab.Files)), ("clipboard", () => Open(Tab.Clipboard, m => m.Clips.SetPreview("نص عربي منسوخ للتجربة فيه كذا كلمة", "https://example.com/some/long/link", "#3E8BFF", "git status"))),
            ("camera", () => Open(Tab.Camera, m => m.Camera.SetPreview(CameraState.Missing))), ("snake", () => Open(Tab.Games, m => m.Games.SetPreview(9, new([2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 0, 0, 2, 0, 4])))),
            ("tiles", () => Open(Tab.Games, m => { m.Games.SetPreview(0, new([2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 0, 0, 2, 0, 4])); m.Games.Kind = GameKind.Tiles; })), ("memory", () => Open(Tab.Games, m => { m.Games.Kind = GameKind.Memory; m.Games.Flip(3); m.Games.Flip(8); })), ("xo", () => Open(Tab.Games, m => { m.Games.Kind = GameKind.Xo; m.Games.Xo.Play(4, Mark.X); m.Games.Xo.Play(0, Mark.O); })),
            ("monitor", () => Open(Tab.Monitor, m => m.Monitor.SetPreview())), ("tools", () => Open(Tab.Tools)), ("tools-white", () => Open(Tab.Tools, m => m.Prefs.Look = Look.White)),
        };
        var only = Environment.GetEnvironmentVariable("GEZIRA_ONLY")?.Split(',');
        var failed = 0;
        void Take(string name, Func<FrameworkElement> make, double w, double h)
        {
            if (only is not null && !only.Any(o => name.StartsWith(o, StringComparison.Ordinal))) return;
            try
            {
                var e = new Border { Child = make(), Background = Landscape.Gradient([Palette.Rgb(0x8FA9C4), Palette.Rgb(0xC9D3DC)], [0, 1]), Width = w, Height = h };
                System.Windows.Documents.TextElement.SetFontFamily(e, Ui.Font);
                TextOptions.SetTextRenderingMode(e, TextRenderingMode.Grayscale);
                // An element off the screen is laid out by a source that never shows.
                using var source = new System.Windows.Interop.HwndSource(new("snapshot") { WindowStyle = unchecked((int)0x80000000), Width = (int)w, Height = (int)h, PositionX = -9000 }) { RootVisual = e };
                for (var i = 0; i < 3; i++) { e.UpdateLayout(); Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
                if (name.StartsWith("files", StringComparison.Ordinal)) { var f = new DispatcherFrame(); _ = Task.Delay(900).ContinueWith(_ => f.Continue = false, TaskScheduler.Default); Dispatcher.PushFrame(f); }
                var b = new RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32);
                b.Render(e);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(b) } };
                using var file = File.Create(Path.Combine(folder, name + ".png"));
                png.Save(file);
            }
            catch (Exception x) { failed++; File.AppendAllText(Path.Combine(folder, "errors.txt"), $"{name}: {x}\n\n"); }
        }
        foreach (var (name, make) in states)
        {
            AppModel? made = null;
            try { made = make(); } catch (Exception x) { failed++; File.AppendAllText(Path.Combine(folder, "errors.txt"), $"{name}: {x}\n\n"); continue; }
            var m = made;
            Take(name, () => IslandWindow.Still(m), m.IsOpen ? m.OpenSize.Width + 80 : 700, m.IsOpen ? m.OpenSize.Height + 40 : 60);
        }
        foreach (var p in Enum.GetValues<SettingsPage>())
            Take("settings-" + p.ToString().ToLowerInvariant(), () => new Border { Background = Palette.Hex(0x17181C), FlowDirection = FlowDirection.RightToLeft, Child = SettingsWindow.Root(new(Sample(m => m.Prefs.Mcp = true), Palette.Dark), () => p, _ => { }) }, 840, 1000);
        return failed;
    }
}
