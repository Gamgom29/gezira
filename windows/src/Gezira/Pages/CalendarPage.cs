using System.Windows.Automation;
using System.Windows.Shapes;

namespace Gezira;

public static partial class Pages
{
    public static UIElement CalendarPage(Ui u)
    {
        var m = u.M;
        var month = m.Now.LocalDateTime.Date;
        var selected = "";
        string Day() => selected.Length == 0 ? m.Today : selected;
        void Go(DateTime d) { month = d; m.Calendar.Show(d); }
        m.Calendar.Show(month);

        FrameworkElement Cell(Ui v, string d)
        {
            var isToday = d == m.Today;
            bool Busy() => m.Calendar.Events.ContainsKey(d) || m.Records.Tasks.Exists(t => t.Day == d && !t.IsDone);
            var ink = isToday ? v.C.OnAccent : v.C.Ink;
            var dot = new Ellipse { Width = 4, Height = 4, Fill = isToday ? v.C.OnAccent : v.Sky, Margin = new(0, 0, 3, 0) }.End();
            v.Live(Busy, b => dot.Visibility = b ? Visibility.Visible : Visibility.Collapsed);
            var number = v.Text(int.Parse(d[^2..]).ToString(), 11.5, 500, ink).Center();
            var b = v.Tap(Ui.Z(number, dot), () => selected = d);
            b.Radius = new(12);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            v.Live(() => d == Day(), on => { b.SetFill(isToday ? v.Sky : on ? v.C.Raised : Palette.Clear); number.FontWeight = on || isToday ? FontWeights.Bold : FontWeights.Medium; AutomationProperties.SetItemStatus(b, on ? "متحدد" : Busy() ? "فيه مواعيد" : ""); });
            if (!isToday) b.HoverFill = v.C.Raised;
            AutomationProperties.SetName(b, DayKey.Date(d) is { } x ? DayName(x) : d);
            return b.Size(36, 25).Center();
        }
        var grid = Ui.V(2,
            Ui.H(6, u.Text(() => $"{ArabicText.Month(month)} {month.Year}", 13, 700), u.Text(() => { var h = m.Hijri(new(month.Year, month.Month, 15)); return $"{h.MonthName} {h.Year}"; }, 10.5, 400, () => u.C.Ink2), Ui.Spacer(),
                u.IconButton("chevron.right", "الشهر اللي فات", () => Go(new DateTime(month.Year, month.Month, 1).AddMonths(-1)), 10, 22),
                u.IconButton("circle.fill", "النهارده", () => { selected = ""; Go(m.Now.LocalDateTime.Date); }, 6, 22),
                u.IconButton("chevron.left", "الشهر الجاي", () => Go(new DateTime(month.Year, month.Month, 1).AddMonths(1)), 10, 22)),
            Ui.Cells(7, new[] { "س", "ح", "ن", "ث", "ر", "خ", "ج" }.Select(d => u.Text(d, 9.5, 500, u.C.Ink2).CenterX())),
            u.Slot(() => (month.Year, month.Month, m.Today, u.Sky), v => Ui.Cells(7, MonthGrid.Weeks(month).SelectMany(w => w).Select(d => d is null ? new Border() : (UIElement)Cell(v, d)))).Grow());

        return Ui.H(24, grid.Size(370).Tall(), u.Rule(), Agenda(u, Day).Tall().Grow(),
            u.If(() => !m.Calendar.HasLinks, v => Ui.H(24, v.Rule().Size(1, 150), Ui.V(9, v.Icon("calendar", 22, v.Sky).CenterX(), v.Text("اعرض مواعيدك من Google أو Outlook أو iCloud هنا", 12).Wrap(TextAlignment.Center), v.Pill("اربط الكالندر", () => m.OpenSettings(SettingsPage.Connections), null, v.Sky, v.C.OnAccent, 12, 700).CenterX()).Size(180))));
    }

    private static FrameworkElement Agenda(Ui u, Func<string> day)
    {
        var m = u.M;
        UIElement Event(Ui v, CalendarService.Event e)
        {
            var title = v.Text(e.Title, 12.5, 500, e.End < m.Now ? v.C.Ink2 : v.C.Ink);
            return Ui.H(8, new Border { Width = 4, Height = 18, CornerRadius = new(2), Background = Palette.Hex(e.Color) }, title.Grow(),
                e.Info.Link is { } link ? v.Pill("ادخل", () => Web.Open(link.ToString()), null, v.Sky, v.C.OnAccent, 11.5, 600, 21, 9) : null,
                v.Text(e.Info.IsAllDay ? "طول اليوم" : m.Clock(e.Start), 12.5, 500, v.C.Ink2)).Size(double.NaN, 24);
        }
        UIElement Task(Ui v, TaskItem t)
        {
            var title = v.Text(t.Title, 12.5);
            if (t.IsDone) title.TextDecorations = TextDecorations.Strikethrough;
            var b = v.Tap(Ui.H(7, v.Icon(t.IsDone ? "checkmark.circle.fill" : "circle", 13, t.IsDone ? v.C.Good : v.C.Task), title.Grow(), ArabicText.TimeRange(t) is { } r ? v.Text(r, 12.5, 500, v.C.Ink2) : null), () => m.ToggleTask(t.Id)).Size(double.NaN, 24);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(b, t.Title);
            return Removable(v, b, t);
        }
        return Ui.V(7,
            Ui.H(7, u.Text(() => DayKey.Date(day()) is { } d ? DayName(d) : "", 13, 700), u.Text(() => DayKey.Date(day()) is { } d ? $"{m.Hijri(d).Day} {m.Hijri(d).MonthName}" : "", 11, 500, () => u.Sky)),
            u.Slot(() => (day(), m.Calendar.Events, string.Join('|', m.Records.Tasks.Where(t => t.Day == day()).Select(t => $"{t.Id}{t.IsDone}{t.Title}"))), v =>
            {
                var events = m.Calendar.Events.GetValueOrDefault(day()) ?? [];
                var tasks = m.Records.Tasks.Where(t => t.Day == day()).ToList();
                return events.Count + tasks.Count == 0 ? v.Text("مفيش حاجة في اليوم ده", 12, 400, v.C.Ink2).Center() : Ui.Scroll(Ui.V(3, [.. events.Select(e => Event(v, e)), .. tasks.Select(t => Task(v, t))]));
            }).Grow(),
            u.Field("تاسك في اليوم ده، واضغط Enter", b => { m.AddTask(b.Text, null, null, day()); b.Text = ""; }, out _));
    }
}
