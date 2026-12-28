using System.Windows.Automation;
using System.Windows.Input;

namespace Gezira;

/// <summary>Turns the horizon into a slider under the sun. `live` sets the value while dragging.</summary>
public sealed class Scrubber : Border
{
    public Scrubber(Ui u, Func<double> value, Action<double> set, string label, double steps = 0, bool live = false)
    {
        var m = u.M;
        Height = 34;
        Background = Palette.Clear;
        Cursor = Cursors.Hand;
        FlowDirection = FlowDirection.LeftToRight;
        AutomationProperties.SetName(this, label);
        u.Live(() => (int)(value() * 100), v => AutomationProperties.SetItemStatus(this, v + "%"));
        void Move(MouseEventArgs e)
        {
            var f = Math.Clamp((e.GetPosition(this).X - SceneLayout.Margin) / Math.Max(1, ActualWidth - 2 * SceneLayout.Margin), 0, 1);
            if (steps > 0) f = Math.Round(f * steps) / steps;
            if (live) set(f); else m.Scrub = f;
            m.Notify();
        }
        void End() { if (m.Scrub is { } f) { m.Scrub = null; set(f); m.Notify(); } }
        MouseLeftButtonDown += (_, e) => { CaptureMouse(); Move(e); };
        MouseMove += (_, e) => { if (IsMouseCaptured) Move(e); };
        MouseLeftButtonUp += (_, _) => { if (IsMouseCaptured) { End(); ReleaseMouseCapture(); } };
        LostMouseCapture += (_, _) => m.Scrub = null;
        MouseWheel += (_, e) =>
        {
            var step = steps > 0 ? 1 / steps : 0.02;
            set(Math.Clamp(value() + (e.Delta > 0 ? step : -step), 0, 1));
            m.Notify();
            e.Handled = true;
        };
        u.Done(() => m.Scrub = null);
    }
}

/// <summary>The minutes of an hour under the line.</summary>
public sealed class FocusScale : FrameworkElement
{
    private readonly Palette c;
    private double lit;
    private Brush color = Brushes.White;
    public FocusScale(Palette palette) { c = palette; Height = 44; IsHitTestVisible = false; FlowDirection = FlowDirection.LeftToRight; }
    public void Update(double l, Brush b) { (lit, color) = (l, b); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        var w = ActualWidth - 2 * SceneLayout.Margin;
        for (var m = 0; m <= 60; m++)
        {
            double x = SceneLayout.Margin + w * m / 60, tall = m % 5 == 0 ? 16 : 9, wide = m % 5 == 0 ? 2.5 : 1.5;
            var on = m / 60.0 <= lit + 0.0001;
            d.DrawRoundedRectangle(on ? color : c.Track, null, new(x - wide / 2, 6, wide, tall), wide / 2, wide / 2);
            if (m % 5 != 0) continue;
            var t = new FormattedText(m.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, on ? color : c.Ink2, 1);
            d.DrawText(t, new(x - t.Width / 2, 34 - t.Height / 2));
        }
    }
}

public static partial class Pages
{
    /// <summary>The line is an hour: drag the sun to choose how long, then watch it go back.</summary>
    public static UIElement Focus(Ui u) => u.Slot(() => u.M.FocusMode, v => FocusBody(v, v.M.FocusMode), true);

    private static UIElement FocusBody(Ui u, FocusMode mode)
    {
        var m = u.M;
        var line = m.Scene.Horizon;
        bool IsActive() => mode switch { FocusMode.Pomodoro => m.Pomodoro.Countdown.IsActive || m.Pomodoro.Phase != FocusPhase.Work, FocusMode.Timer => m.Countdown.IsActive, _ => m.Stopwatch.IsActive };
        bool IsRunning() => mode switch { FocusMode.Pomodoro => m.Pomodoro.Countdown.IsRunning, FocusMode.Timer => m.Countdown.IsRunning, _ => m.Stopwatch.IsRunning };
        string Time() => Countdown.Format(mode switch { FocusMode.Pomodoro => m.Pomodoro.Countdown.Remaining(m.Now), FocusMode.Timer => m.Countdown.Remaining(m.Now), _ => Math.Floor(m.Stopwatch.Elapsed(m.Now)) });
        double Minutes() => (mode == FocusMode.Pomodoro ? m.Pomodoro.Countdown : m.Countdown).Remaining(m.Now) / 60;
        void SetMinutes(int n) { if (mode == FocusMode.Pomodoro) m.Set(p => p.Focus.Work = n); else m.Countdown.SetDuration(n * 60); }

        var time = u.Text(Time, 60, 600, () => IsRunning() ? u.Sky : u.C.Ink).Start();
        time.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        time.LineHeight = 66;
        time.FlowDirection = FlowDirection.LeftToRight;
        System.Windows.Documents.Typography.SetNumeralAlignment(time, FontNumeralAlignment.Tabular);
        FrameworkElement note = mode switch
        {
            FocusMode.Pomodoro => Ui.H(6, u.Text(() => m.Pomodoro.Phase switch { FocusPhase.Work => "تركيز", FocusPhase.ShortBreak => "استراحة قصيرة", _ => "استراحة طويلة" }, 14, 500, () => u.C.Ink2),
                u.Slot(() => (m.Prefs.Focus.Total, m.Pomodoro.Completed, u.Sky), v => Ui.H(6, [.. Enumerable.Range(0, m.Prefs.Focus.Total).Select(i => new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = i < m.Pomodoro.Completed ? v.Sky : Palette.Fade(v.C.Ink, 0.35) })]))),
            FocusMode.Timer => u.Text(() => IsActive() ? "الشمس راجعة مع الوقت" : "اسحب الشمس على الخط تختار المدة", 14, 500, () => u.C.Ink2),
            _ => u.Text("بيعد لحد ما توقّفه", 14, 500, u.C.Ink2),
        };
        FocusDay Log() => m.Records.FocusLog.GetValueOrDefault(m.Today) ?? new();
        FrameworkElement today = Ui.V(5, u.Text(() => $"النهارده {Log().Minutes} د · {Log().Sessions} جلسة", 12, 600), Bar(u, () => Log().Minutes / (double)Math.Max(1, m.Prefs.Focus.DailyGoal), () => u.Sky).Size(130, 5).Start());
        var scale = new FocusScale(u.C);
        u.Live(() => (Math.Round(m.LineProgress ?? 0, 3), u.Sky), v => scale.Update(v.Item1, v.Item2));

        var go = u.Slot(() => (IsRunning(), IsActive(), u.Sky), v =>
        {
            var b = v.Pill(IsRunning() ? "وقّف" : IsActive() ? "كمّل" : "ابدأ", () => { if (mode == FocusMode.Pomodoro) m.TogglePomodoro(); else if (mode == FocusMode.Timer) m.ToggleTimer(); else m.ToggleStopwatch(); }, null, v.Sky, v.C.OnAccent, 15, 700, 36, 24);
            return Ui.H(10, b,
                mode == FocusMode.Pomodoro ? v.IconButton("forward.end.fill", "اللي بعدها", () => m.Pomodoro.Skip(m.Prefs.Focus, DateTimeOffset.Now), 14, 34) : null,
                IsActive() ? v.IconButton("arrow.counterclockwise", "من الأول", () => { if (mode == FocusMode.Pomodoro) m.Pomodoro.Reset(m.Prefs.Focus); else if (mode == FocusMode.Timer) m.Countdown.Stop(); else m.Stopwatch.Reset(); }, 14, 34) : null);
        });
        var f = m.Prefs.Focus;
        FrameworkElement? settings = mode != FocusMode.Pomodoro ? null : Ui.H(24,
            Stepper(u, "استراحة قصيرة", () => f.ShortBreak, v => m.Set(p => p.Focus.ShortBreak = v), 1, 30, 1, "د"),
            Stepper(u, "استراحة طويلة", () => f.LongBreak, v => m.Set(p => p.Focus.LongBreak = v), 5, 60, 5, "د"),
            Stepper(u, "جلسات قبل الطويلة", () => f.BeforeLong, v => m.Set(p => p.Focus.BeforeLong = v), 1, 8, 1, ""),
            Stepper(u, "إجمالي الجلسات", () => f.Total, v => m.Set(p => p.Focus.Total = v), 1, 12, 1, ""),
            Stepper(u, "هدف اليوم", () => f.DailyGoal, v => m.Set(p => p.Focus.DailyGoal = v), 15, 600, 15, "د"));
        return Ui.Z(
            Ui.H(0, Ui.V(0, time, note.Start()).Top(), Ui.Spacer(),
                Ui.V(16, u.Segments(Enum.GetValues<FocusMode>(), () => m.FocusMode, x => m.FocusMode = x, x => x.Title()).End(), mode == FocusMode.Pomodoro ? today.End() : null).Top()).Margin(30, m.Notch.Height + 12, 30, 0).Top(),
            scale.Margin(0, line + 7, 0, 0).Top(),
            mode == FocusMode.Stopwatch ? null : u.If(() => !IsActive(), v => new Scrubber(v, () => Minutes() / 60, x => SetMinutes(Math.Max(1, (int)Math.Round(x * 60))), "المدة", 60, true)).Margin(0, line - 17, 0, 0).Top(),
            Ui.H(20, go, Ui.Spacer(), settings).Size(double.NaN, 50).Margin(30, line + 78, 30, 0).Top());
    }

    /// <summary>A thin bar filled from the leading side.</summary>
    public static FrameworkElement Bar(Ui u, Func<double> value, Func<Brush> color)
    {
        var fill = new Border { CornerRadius = new(2.5), HorizontalAlignment = HorizontalAlignment.Left };
        var track = new Border { Background = u.C.Track, CornerRadius = new(2.5), Child = fill };
        void Fit() => fill.Width = Math.Max(0, track.ActualWidth * Math.Clamp(value(), 0, 1));
        track.SizeChanged += (_, _) => Fit();
        u.Live(value, _ => Fit());
        u.Live(color, b => fill.Background = b);
        return track;
    }

    private static FrameworkElement Stepper(Ui u, string title, Func<int> get, Action<int> set, int min, int max, int step, string unit) => Ui.V(2,
        u.Text(title, 11.5, 400, u.C.Ink2).CenterX(),
        Ui.H(4, u.IconButton("minus", "قلّل " + title, () => set(Math.Max(min, get() - step)), 9, 20), u.Text(() => unit.Length == 0 ? get().ToString() : $"{get()} {unit}", 13, 700, () => u.Sky).With(t => { t.MinWidth = 44; t.TextAlignment = TextAlignment.Center; }),
            u.IconButton("plus", "زوّد " + title, () => set(Math.Min(max, get() + step)), 9, 20)).CenterX());
}
