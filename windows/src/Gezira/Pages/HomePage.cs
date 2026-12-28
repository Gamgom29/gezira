using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Shapes;

namespace Gezira;

public static partial class Pages
{
    /// <summary>Puts the middle of an element at a point. Only the element itself takes the pointer.</summary>
    private static void Pin(Canvas c, UIElement e, double x, double y)
    {
        const double w = 160, h = 80;
        if (e is FrameworkElement f) f.Center().FlowDirection = FlowDirection.RightToLeft;
        var box = new Grid { Width = w, Height = h, Children = { e } };
        Canvas.SetLeft(box, x - w / 2);
        Canvas.SetTop(box, y - h / 2);
        c.Children.Add(box);
    }

    private static string DayName(DateTime d) => $"{ArabicText.Weekday(d)} {ArabicText.DayMonth(d)}";
    // Marks, because WPF does not follow embeddings or isolates here.
    private static string Isolate(string s) => $"\u200E{s}\u200E";
    private static string Percent(double v) => $"{(int)Math.Round(v * 100)}%";

    /// <summary>Today on the horizon: what is next, the prayers on the line and the tasks under it.</summary>
    public static UIElement Home(Ui u)
    {
        var m = u.M;
        return u.Slot(() => (m.Reading, m.ShowsWeek), v => m.Reading is { } page ? Ground(v, ReadingView(v, page)) : m.ShowsWeek ? Ground(v, Week(v)) : TodayPage(v), true);
    }

    private static UIElement TodayPage(Ui u)
    {
        var m = u.M;
        var line = m.Scene.Horizon;
        bool Shows(HomeWidget w) => !m.Prefs.HiddenWidgets.Contains(w);
        return Ui.Z(
            Ui.H(0,
                u.If(() => Shows(HomeWidget.Worship), NextPrayer).Top(), Ui.Spacer(),
                u.If(() => Shows(HomeWidget.Clock), v => ClockFace(v, null)).Size(double.NaN, 96).Top()).Margin(30, m.Notch.Height + 12, 30, 0).Top(),
            u.Slot(() => Shows(HomeWidget.Tasks), v => DayTrack(v, line, Shows(HomeWidget.Tasks))),
            u.If(() => Shows(HomeWidget.Reading), ReadingLine).Margin(22, line - 40, 22, 0).Top(),
            Ui.H(12,
                u.If(() => Shows(HomeWidget.Tasks), TaskField),
                u.If(() => Shows(HomeWidget.Tasks), RestOfTasks).Grow(),
                u.If(() => !Shows(HomeWidget.Tasks), _ => Ui.Spacer()).Grow(0.001),
                u.If(() => Shows(HomeWidget.Music), NowPlaying),
                u.If(() => Shows(HomeWidget.Habits), HabitDots),
                u.IconButton("chart.xyaxis.line", "الأسبوع", () => m.ShowsWeek = true, 14)).Size(double.NaN, 30).Margin(26, line + 106, 26, 0).Top());
    }

    /// <summary>The big words in the sky.</summary>
    public static FrameworkElement Hero(Ui u, Func<string> title, Func<string> detail, double size = 34) =>
        Ui.V(0, u.Text(title, size, 700).Start(), u.Text(detail, 15, 500, () => u.C.Ink2).Start());

    private static UIElement NextPrayer(Ui u)
    {
        var m = u.M;
        return u.Slot(() => m.IsCalling ? 0 : m.Fast is not null ? 1 : 2, v =>
        {
            if (m.IsCalling)
            {
                PrayerMoment P() => m.Schedule.Today.Moments.LastOrDefault(x => x.Prayer != Prayer.Sunrise && x.Date <= m.Now) ?? m.Next;
                return Hero(v, () => "حان وقت " + (P().Prayer == Prayer.Maghrib && m.RamadanDay is not null ? "الفطار" : P().Name), () => m.Clock(P().Date));
            }
            // The prayer after it is worth a word only when it is not the same moment.
            return m.Fast is not null
                ? Hero(v, () => m.Fast is { } f ? $"{f.Phase.Title()} {f.RemainingText(m.Now)}" : "", () => m.Fast is { } f && m.Next.Date == f.End ? $"{m.Next.Name} {m.Clock(f.End)}" : $"{m.Next.Name} {m.TimeToNext}", 29)
                : Hero(v, () => m.Next.Name, () => m.TimeToNext);
        });
    }

    /// <summary>Prayer names and times under their marks on the line.</summary>
    private static void PrayerLabels(Ui u, Canvas c, double line)
    {
        var m = u.M;
        foreach (var t in m.Schedule.Today.Moments)
        {
            var next = t == m.Next;
            var s = Ui.V(-3, u.Text(t.Name, 12.5, next ? 700 : 500, next ? u.C.Sky(t.Prayer) : u.C.Ink).CenterX(), u.Text(m.Clock(t.Date, false), 11.5, 500, next ? u.C.Sky(t.Prayer) : u.C.Ink2).CenterX());
            s.IsHitTestVisible = false;
            Pin(c, s, m.AxisX(t.Date), line + 24);
        }
    }

    // Tasks on the line

    private sealed record Placed(TaskItem Task, double Right, double Width, double Visible, int Row);

    /// <summary>Which of today's tasks fit under the line and where, and the rest: without a time, late, or with no room left.</summary>
    private static (List<Placed> Placed, List<TaskItem> Others) Plan(AppModel m)
    {
        var axis = m.Axis;
        var all = m.AllTasks(m.Today);
        var timed = all.Where(t => t.Day == m.Today && t is { Start: not null, End: not null }).OrderBy(t => t.Start).ToList();
        var sizes = timed.Select(t =>
        {
            double right = axis.X(t.Start!.Value), width = Math.Max(6, right - axis.X(Math.Max(t.End!.Value, t.Start.Value + 5)));
            return (Right: right, Width: width, Visible: Math.Max(width, Math.Min(AppModel.Width(t.Title, 12) + 20, 150)));
        }).ToList();
        var rows = DayAxis.Rows(sizes.Select(s => (s.Right - s.Visible, s.Right)), 2);
        var placed = timed.Select((t, i) => rows[i] is { } r ? new Placed(t, sizes[i].Right, sizes[i].Width, sizes[i].Visible, r) : null).OfType<Placed>().ToList();
        return (placed, [.. all.Where(t => placed.All(p => p.Task.Id != t.Id))]);
    }

    private static string TaskKey(AppModel m) => $"{m.Today} {m.Axis.Start} {m.Axis.End} {m.OpenSize.Width} " + string.Join('|', m.Records.Tasks.Where(t => !t.IsDone || t.Day == m.Today).Select(t => $"{t.Id}{t.Title}{t.Day}{t.Start}{t.End}{t.IsDone}{t.IsActive(m.Today, m.MinuteOfDay)}"));

    private static UIElement DayTrack(Ui u, double line, bool showsTasks)
    {
        var m = u.M;
        var c = new Canvas { FlowDirection = FlowDirection.LeftToRight };
        if (showsTasks)
        {
            var pick = new Border { Background = Palette.Clear, Height = 102, Width = m.OpenSize.Width };
            Ui.Label(pick, "اضغط على أي ساعة، أو اسحب على مدة، وضيف تاسك");
            Canvas.SetTop(pick, line - 6);
            double from = 0;
            void Move(MouseEventArgs e)
            {
                int Snap(double x) => (int)Math.Round(m.Axis.Minute(x) / 15) * 15;
                int a = Snap(from), b = Snap(e.GetPosition(pick).X), start = Math.Min(Math.Min(a, b), 1425);
                m.Draft = new(start, Math.Min(1440, a == b ? start + 60 : Math.Max(a, b)));
                m.Notify();
            }
            pick.MouseLeftButtonDown += (_, e) => { from = e.GetPosition(pick).X; pick.CaptureMouse(); Move(e); };
            pick.MouseMove += (_, e) => { if (pick.IsMouseCaptured) Move(e); };
            pick.MouseLeftButtonUp += (_, _) => { if (!pick.IsMouseCaptured) return; pick.ReleaseMouseCapture(); m.WantsTaskField++; m.Notify(); };
            c.Children.Add(pick);
        }
        c.Children.Add(u.Slot(() => (m.Today, m.Next, m.Axis.Start, m.Axis.End, m.Prefs.CityId, m.Prefs.HijriShift), v => { var k = new Canvas(); PrayerLabels(v, k, line); return k; }));
        if (!showsTasks) return c;
        var draft = new Rectangle { RadiusX = 7, RadiusY = 7, Height = 24, Fill = Palette.Fade(u.C.Task, 0.2), Stroke = u.C.Task, StrokeThickness = 1.2, StrokeDashArray = [3, 3], IsHitTestVisible = false };
        Canvas.SetTop(draft, line + 45);
        c.Children.Add(draft);
        u.Live(() => m.Draft, d =>
        {
            draft.Visibility = d is null ? Visibility.Collapsed : Visibility.Visible;
            if (d is null) return;
            double right = m.Axis.X(d.Start), left = m.Axis.X(d.End);
            draft.Width = Math.Max(8, right - left);
            Canvas.SetLeft(draft, left);
        });
        c.Children.Add(u.Slot(() => TaskKey(m), v =>
        {
            var k = new Canvas();
            foreach (var p in Plan(m).Placed)
            {
                var b = TaskBlock(v, p);
                Canvas.SetLeft(b, p.Right - p.Visible);
                Canvas.SetTop(b, line + 45 + p.Row * 27);
                k.Children.Add(b);
            }
            return k;
        }));
        return c;
    }

    private static FrameworkElement TaskBlock(Ui u, Placed p)
    {
        var m = u.M;
        var t = p.Task;
        var active = t.IsActive(m.Today, m.MinuteOfDay);
        var color = active ? u.C.Good : u.C.Task;
        var title = u.Text(t.Title, 12, 600).Margin(9, 0, 5, 0);
        if (t.IsDone) title.TextDecorations = TextDecorations.Strikethrough;
        var body = Ui.Z(
            new Border { Background = Palette.Fade(color, t.IsDone ? 0.12 : active ? 0.42 : 0.26), CornerRadius = new(2, 7, 7, 2), Width = p.Width }.Start(),
            new Border { Background = color, Width = 2.5 }.Start(), title);
        var tap = u.Tap(body, () => m.ToggleTask(t.Id));
        tap.HorizontalContentAlignment = HorizontalAlignment.Stretch; tap.VerticalContentAlignment = VerticalAlignment.Stretch;
        Ui.Label(tap, t.Title + "\n" + ArabicText.TimeRange(t));
        AutomationProperties.SetItemStatus(tap, t.IsDone ? "خلصت" : "لسه");
        return Removable(u, tap, t).Size(p.Visible, 24).With(x => { x.FlowDirection = FlowDirection.RightToLeft; if (t.IsDone) x.Opacity = 0.55; });
    }

    /// <summary>A small cross appears over a task under the pointer.</summary>
    private static Grid Removable(Ui u, UIElement body, TaskItem t)
    {
        var x = u.Tap(u.Icon("xmark", 8, Brushes.White), () => u.M.RemoveTask(t.Id), "امسح").Size(17, 17).End().Margin(0, 0, 3, 0);
        x.Radius = new(8.5);
        x.SetFill(Palette.Hex(0, 0.7));
        x.VerticalAlignment = VerticalAlignment.Center;
        x.Visibility = Visibility.Collapsed;
        var g = Ui.Z(body, x);
        g.Background = Palette.Clear;
        g.MouseEnter += (_, _) => x.Visibility = Visibility.Visible;
        g.MouseLeave += (_, _) => x.Visibility = Visibility.Collapsed;
        return g;
    }

    // The row at the bottom

    private static UIElement RestOfTasks(Ui u) => u.Slot(() => TaskKey(u.M), v => Ui.Scroll(Ui.H(12, [.. Plan(v.M).Others.Select(t => Chip(v, t))]), horizontal: true));

    private static UIElement Chip(Ui u, TaskItem t)
    {
        var late = string.CompareOrdinal(t.Day, u.M.Today) < 0;
        var title = u.Text(t.Title, 12.5, 500, t.IsDone ? u.C.Ink2 : u.C.Ink);
        title.MaxWidth = 260;
        if (t.IsDone) title.TextDecorations = TextDecorations.Strikethrough;
        var tap = u.Tap(Ui.H(5, u.Icon(t.IsDone ? "checkmark.circle.fill" : "circle", 13, t.IsDone ? u.C.Good : late ? u.C.Bad : u.C.Ink2), title), () => u.M.ToggleTask(t.Id), late ? "متأخرة من يوم تاني" : ArabicText.TimeRange(t) ?? t.Title);
        tap.Padding = new(0, 0, 20, 0);
        tap.Height = 28;
        AutomationProperties.SetName(tap, t.Title);
        AutomationProperties.SetItemStatus(tap, t.IsDone ? "خلصت" : late ? "متأخرة" : "لسه");
        return Removable(u, tap, t);
    }

    private static UIElement TaskField(Ui u)
    {
        var m = u.M;
        void Add(TextBox b)
        {
            var d = m.Draft;
            m.AddTask(b.Text, d?.Start, d is null ? null : d.End > d.Start ? d.End : Math.Min(1440, d.Start + 30));
            b.Text = "";
            m.Draft = null;
        }
        var clock = u.IconButton(() => m.Draft is null ? "clock" : "xmark", () => m.Draft is null ? "حط وقت للتاسك" : "من غير وقت", () =>
        {
            if (m.Draft is not null) { m.Draft = null; return; }
            var s = Math.Min(1380, (m.MinuteOfDay + 29) / 30 * 30);
            m.Draft = new(s, s + 30);
            m.WantsTaskField++;
        }, 13, 24, () => m.Draft is null ? u.C.Ink2 : u.C.Task);
        FrameworkElement Time(Func<TaskDraft, int> get, Func<TaskDraft, int, TaskDraft> set, string name)
        {
            void Step(int by) { if (m.Draft is { } d) { m.Draft = set(d, Math.Clamp(get(d) + by, 0, 1440)); m.Notify(); } }
            var e = Ui.H(0, u.IconButton("minus", name + " أبدر", () => Step(-15), 8, 18, u.C.Ink2), u.Text(() => m.Draft is { } d ? ArabicText.Clock(get(d)) : "", 12, 600, () => u.C.Task).Size(58).With(t => t.TextAlignment = TextAlignment.Center), u.IconButton("plus", name + " أأخر", () => Step(15), 8, 18, u.C.Ink2));
            e.Background = Palette.Clear;
            e.MouseWheel += (_, x) => { Step(x.Delta > 0 ? 15 : -15); x.Handled = true; };
            return e;
        }
        var times = u.If(() => m.Draft is not null, _ => Ui.H(1,
            Time(d => d.Start, (d, x) => new(Math.Min(x, 1425), Math.Max(d.End, Math.Min(x, 1425) + 15)), "البداية"), u.Text("–", 12, 500, u.C.Ink2), Time(d => d.End, (d, x) => d with { End = Math.Max(x, d.Start + 15) }, "النهاية")));
        var field = u.Field("تاسك جديدة، أو اضغط على ساعة في الخط", Add, out var box, height: 28, size: 12.5);
        field.Background = Palette.Clear;
        field.Padding = new(4, 0, 0, 0);
        // A click, a drag on the line or the shortcut puts the cursor here.
        u.OnChange(() => m.WantsTaskField, _ => { Window.GetWindow(box)?.Activate(); box.Focus(); Keyboard.Focus(box); });
        u.Done(() => m.Draft = null);
        var all = new Border { Child = Ui.H(4, clock, times, field.Grow()), Background = u.C.Raised, CornerRadius = new(14), Height = 28, Padding = new(3, 0, 10, 0) };
        u.Live(() => m.Draft is null, none => all.Width = none ? 290 : 420);
        return all;
    }

    // Habits

    private static UIElement HabitDots(Ui u) => u.Slot(() => u.M.Records.Habits.Count, v => v.M.Records.Habits.Count == 0
        ? v.Pill("ضيف عادة", () => v.M.OpenSettings(SettingsPage.Habits), size: 12)
        : Ui.Scroll(v.Slot(() => string.Join('|', v.M.Records.Habits.Select(h => h.Id)), w => Ui.H(7, [.. w.M.Records.Habits.Select(h => HabitRing(w, h, 28))])), horizontal: true).With(s => s.MaxWidth = 5 * 35 - 7));

    private static UIElement HabitRing(Ui u, Habit h, double side)
    {
        var m = u.M;
        return u.Slot(() => (m.Records.HabitCount(h, m.Today), h.Symbol, h.Color, h.Target, h.Name, m.Today), v =>
        {
            var color = Palette.Hex(h.Color);
            var done = m.Records.HabitProgress(h, m.Today);
            var streak = m.Records.HabitStreak(h, m.Now);
            var t = v.Tap(Ui.Z(done < 1 ? v.Ring(() => done, () => color, 2.5).Size(side, side) : null, v.Icon(done >= 1 ? "checkmark" : h.Symbol, side * 0.42, done >= 1 ? Brushes.Black : v.C.Ink).Center()),
                () => m.Edit(r => r.TapHabit(h, m.Today)), $"{h.Name}: {m.Records.HabitCount(h, m.Today)} من {h.Target}" + (streak > 0 ? $"، {ArabicText.Days(streak)} ورا بعض" : ""));
            t.Size(side, side).Radius = new(side / 2);
            t.SetFill(done >= 1 ? color : Palette.Fade(color, 0.22));
            return t;
        });
    }

    // The week

    private static WeekChart Chart(Ui u, Func<string, double> value, Func<Brush> color)
    {
        var c = new WeekChart(u.C);
        var m = u.M;
        u.Live(() => { var days = DayKey.Last(7, m.Now); return (string.Join(' ', days.Select(d => value(d).ToString("0.000"))), days[^1], m.Prefs.ChartStyle, color()); },
            k => { var days = DayKey.Last(7, m.Now); c.Update([.. days.Select(value)], days, k.ChartStyle, k.Item4); });
        return c;
    }

    /// <summary>Today's share, the week's average and the week's chart.</summary>
    public static FrameworkElement WeekSummary(Ui u, string name, Func<string, double> value, Func<Brush> color) => Ui.V(3,
        u.Text(name, 15, 700).Start(),
        u.Text(() => $"النهارده {Isolate(Percent(value(u.M.Today)))}، والأسبوع {Isolate(Percent(DayKey.Last(7, u.M.Now).Average(value)))}", 11.5, 400, () => u.C.Ink2).Start(),
        Chart(u, value, color).Grow());

    private static UIElement Week(Ui u)
    {
        var m = u.M;
        FrameworkElement Row(Ui v, Habit h)
        {
            var color = Palette.Hex(h.Color);
            return Ui.H(10, HabitRing(v, h, 34),
                Ui.V(-1, v.Text(h.Name, 13, 600), v.Text(() => { var s = m.Records.HabitStreak(h, m.Now); return Isolate($"{m.Records.HabitCount(h, m.Today)}/{h.Target}") + (s > 0 ? $"  ·  {ArabicText.Days(s)} ورا بعض" : ""); }, 11.5, 500, () => v.C.Ink2)).Grow(),
                Chart(v, d => m.Records.HabitProgress(h, d), () => color).Size(88, 46)).Size(double.NaN, 48).Margin(0, 0, 24, 6);
        }
        return Ui.H(24,
            Ui.V(10,
                Ui.H(8, u.Text("العادات", 15, 700), Ui.Spacer(), u.Pill("العادات والأهداف", () => m.OpenSettings(SettingsPage.Habits), size: 12)),
                Ui.Scroll(u.Slot(() => string.Join('|', m.Records.Habits.Select(h => h.Id + h.Name + h.Color)), v => Ui.Cells(2, m.Records.Habits.Select(h => Row(v, h))).Top())).Grow()).Tall().Grow(),
            u.Rule(),
            WeekSummary(u, "التاسكس", m.Records.TaskProgress, () => u.C.Task).Size(155).Tall(),
            WeekSummary(u, "الصلاة", m.Records.WorshipProgress, () => u.Sky).Size(155).Tall(),
            u.Pill("النهارده", () => m.ShowsWeek = false, size: 12).Top());
    }

    // The prayer page

    /// <summary>The same horizon, with every prayer and its sunnah to tick under its own time.</summary>
    public static UIElement PrayerPage(Ui u)
    {
        var m = u.M;
        var line = m.Scene.Horizon;
        FrameworkElement Ticks(Ui v, string id, string name, Prayer? prayer)
        {
            var big = v.Tap(v.Icon(() => m.Records.IsDone(id, m.Today) ? "checkmark.circle.fill" : "circle", 22, () => m.Records.IsDone(id, m.Today) ? v.Sky : v.C.Ink), () => m.Edit(r => r.ToggleWorship(id, m.Today)), name).Size(60, 28);
            v.Live(() => m.Records.IsDone(id, m.Today), on => AutomationProperties.SetItemStatus(big, on ? "صليتها" : "لسه"));
            return Ui.V(5, big.CenterX(), Ui.H(3, [.. Sunnah.All.Where(s => s.Prayer == prayer).Select(s =>
            {
                var words = v.Text(() => Isolate($"+{s.Rakaas}"), 11, 700, () => m.Records.IsDone(s.Id, m.Today) ? v.C.OnAccent : v.C.Ink);
                var t = v.Tap(words, () => m.Edit(r => r.ToggleWorship(s.Id, m.Today)), s.Name).Size(28, 19);
                t.Radius = new(9.5);
                v.Live(() => m.Records.IsDone(s.Id, m.Today) ? v.Sky : v.C.Raised, t.SetFill);
                return (UIElement)t;
            })]).Size(double.NaN, 19).CenterX());
        }
        return Ui.Z(
            Ui.H(0, NextPrayer(u).As().Top(), Ui.Spacer(), u.Slot(() => m.Prefs.CityId, v => WeekSummary(v, m.City.Name, m.Records.WorshipProgress, () => v.Sky)).Size(175, 106).Top()).Margin(30, m.Notch.Height + 12, 30, 0).Top(),
            u.Slot(() => (m.Today, m.Next, m.Axis.Start, m.Axis.End, m.Prefs.CityId, m.Prefs.HijriShift), v =>
            {
                var c = new Canvas { FlowDirection = FlowDirection.LeftToRight };
                PrayerLabels(v, c, line);
                foreach (var p in PrayerInfo.Obligatory) Pin(c, Ticks(v, p.RecordId(), p.Name(), p), m.AxisX(m.Schedule.Today[p]), line + 71);
                // Duha starts about a quarter of an hour after sunrise; its place is the middle of the morning.
                var x = (m.AxisX(m.Schedule.Today[Prayer.Sunrise]) + m.AxisX(m.Schedule.Today[Prayer.Dhuhr])) / 2;
                Pin(c, Ui.V(-3, v.Text("الضحى", 12.5).CenterX(), v.Text("بعد " + Isolate(m.Clock(m.Schedule.Today[Prayer.Sunrise].AddMinutes(15), false)), 11.5, 400, v.C.Ink2).CenterX()), x, line + 24);
                Pin(c, Ticks(v, Records.Duha, "الضحى", null), x, line + 71);
                return c;
            }),
            Ui.H(16,
                u.Text(() => $"الرواتب {m.Records.SunnahRakaas(m.Today)} من 12", 12.5, 600),
                Ui.Scroll(u.Slot(() => string.Join('|', m.Records.Extras.Select(e => e.Id + e.Name)), v => Ui.H(16, [.. m.Records.Extras.Select(e =>
                    v.Tap(Ui.H(5, v.Icon(() => m.Records.IsDone(e.Id, m.Today) ? "checkmark.circle.fill" : "circle", 13, () => m.Records.IsDone(e.Id, m.Today) ? v.Sky : v.C.Ink2), v.Text(e.Name, 12.5)), () => m.Edit(r => r.ToggleWorship(e.Id, m.Today))).Size(double.NaN, 28))])), horizontal: true).Grow(),
                u.Pill("اقرا الأذكار", () => m.Read(new(m.DueAdhkar ?? DhikrSet.Prayer)), size: 12)).Size(double.NaN, 28).Margin(30, line + 110, 30, 0).Top());
    }

    private static FrameworkElement As(this UIElement e) => (FrameworkElement)e;

    // The clock

    public static FrameworkElement ClockFace(Ui u, ClockStyle? fixedStyle)
    {
        var m = u.M;
        ClockStyle Style() => fixedStyle ?? m.Prefs.ClockStyle;
        Brush Accent() => m.Prefs.ClockColor == 0 ? u.Sky : Palette.Hex(m.Prefs.ClockColor);
        return u.Slot(() => (Style(), m.Prefs.ClockFont, Accent(), m.MinuteOfDay, m.Today, m.Prefs.HijriShift), v => Face(v, Style(), Accent()));
    }

    public static FontFamily Family(ClockFont f) => f switch { ClockFont.Rounded => new("Bahnschrift, Segoe UI"), ClockFont.Serif => new("Cambria, Segoe UI"), ClockFont.Mono => Ui.Mono, _ => Ui.Font };

    private static FrameworkElement Face(Ui u, ClockStyle style, Brush accent)
    {
        var m = u.M;
        var now = m.Now.LocalDateTime;
        var hijri = m.Hijri(now);
        int h = now.Hour, h12 = h % 12 == 0 ? 12 : h % 12, minute = now.Minute;
        string half = h < 12 ? "ص" : "م", time = ArabicText.Clock(h * 60 + minute, false);
        var family = Family(m.Prefs.ClockFont);
        TextBlock T(string s, double size, int weight = 600, Brush? b = null) { var t = u.Text(s, size, weight, b).Start(); t.FontFamily = family; return t; }
        TextBlock Small(string s, double size = 11, int weight = 400, Brush? b = null) => u.Text(s, size, weight, b ?? u.C.Ink2).Start();
        // Big digits come with a lot of air above and below.
        TextBlock Big(string s, double size, Brush? b = null) { var t = T(s, size, 700, b); t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.LineHeight = size * 1.06; return t; }
        var date = Small($"{ArabicText.Weekday(now)}، {ArabicText.DayMonth(now)}");
        var moon = Small($"{hijri.Day} {hijri.MonthName} {hijri.Year} هـ", 11.5, 600, accent);
        FrameworkElement Side() => Ui.V(-1, Small(ArabicText.Weekday(now), 12, 600, u.C.Ink), Small(ArabicText.DayMonth(now), 10.5), Small(half, 11, 700, accent));
        FrameworkElement Flap(int n) => new Border { Width = 46, Height = 44, CornerRadius = new(8), Background = u.C.Raised, Child = Ui.Z(Big(n.ToString("00"), 26).Center(), new Border { Height = 1, Background = Palette.Hex(0, 0.45), VerticalAlignment = VerticalAlignment.Center }) };
        UIElement?[] rows = style switch
        {
            ClockStyle.Digits => [Ui.H(5, Big(time, 32), T(half, 13, 600, u.C.Ink2).Bottom().Margin(0, 0, 0, 4)).Start(), date, moon],
            ClockStyle.Stacked => [Ui.H(10, Ui.V(-4, Big(h12.ToString("00"), 31), Big(minute.ToString("00"), 31, accent)), Side()).Start(), moon],
            ClockStyle.Analog or ClockStyle.Minimal or ClockStyle.Numbered => [Ui.H(8, new Dial(u.C).Size(66, 66).With(d => u.Live(() => m.Now.LocalDateTime.TimeOfDay, t => d.Update(t, style, accent))), Side()).Start(), moon],
            ClockStyle.Ring => [Ui.H(8, Ui.Z(u.Ring(() => (h % 12 + minute / 60.0) / 12, () => accent, 5), u.Ring(() => minute / 60.0, () => Palette.Fade(accent, 0.5), 2).Margin(7, 7, 7, 7), T(time, 13).Center()).Size(66, 66), Side()).Start(), moon],
            ClockStyle.Spoken => [T(ArabicText.SpokenTime(h, minute), 19, 700), date, moon],
            ClockStyle.Flip => [Ui.H(4, Flap(h12), Flap(minute)).Ltr().End(), date, moon],
            ClockStyle.BigDate => [Ui.H(8, Big(now.Day.ToString(), 46, accent), Ui.V(-1, T(ArabicText.Weekday(now), 13), Small(ArabicText.Month(now)), T($"{time} {half}", 12))).Start(), moon],
            ClockStyle.Hijri => [Ui.H(8, Big(hijri.Day.ToString(), 46, accent), Ui.V(-1, T(hijri.MonthName, 13), Small(hijri.Year + " هـ"), T($"{time} {half}", 12))).Start(), date],
            _ => [Mono(Ui.H(8, u.Text(">", 24, 600, accent), u.Text($"{h:00}:{minute:00}", 24, 600)).Ltr().End()), Mono(Small(m.Today)), moon],
        };
        var all = Ui.V(2, rows);
        AutomationProperties.SetName(all, $"{time} {half}، {DayName(now)}");
        return all;
        static T Mono<T>(T e) where T : FrameworkElement { e.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, Ui.Mono); return e; }
    }
}
