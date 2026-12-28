using System.Windows.Media.Animation;

namespace Gezira;

/// <summary>Every page of the island. Each is a function that builds itself once and then follows the model.</summary>
public static partial class Pages
{
    /// <summary>Marks a file dragged out of the island itself.</summary>
    public const string OwnFile = "Gezira.File";

    // Closed

    public static UIElement Idle(Ui u)
    {
        var m = u.M;
        return u.If(() => m.Prefs is { ShowsNext: true, Slim: false } && !m.IsTucked, v => Ui.H(6,
            v.Icon(() => m.Next.Prayer.Symbol(), 11, () => v.Sky), v.Text(() => m.Fast is { Phase: FastPhase.Fasting } ? "الفطار" : m.Next.Name, 12, 600, () => v.C.Ink2),
            Ui.Spacer(),
            v.Text(() => { var s = (int)Math.Ceiling((m.Next.Date - m.Now).TotalMinutes); return s < 60 ? $"{s}د" : $"{s / 60}:{s % 60:00}"; }, 12, 600, () => v.C.Ink2)).Margin(14, 0, 14, 0));
    }

    public static UIElement Live(Ui u)
    {
        var m = u.M;
        var side = u.Slot(() => (m.Radio.IsOn, m.Music.IsPlaying, m.LastHourOfFast?.Phase, m.LiveTime is not null), v =>
            m.Radio.IsOn ? v.Icon("dot.radiowaves.left.and.right", 14)
            : m.Music.IsPlaying ? v.Artwork(() => m.Music.Artwork, 21, 6)
            : m.LastHourOfFast is { } f ? v.Icon(() => f.Phase.Symbol(), 13, () => v.Sky)
            : m.LiveTime is not null ? v.Icon(() => "timer", 14, () => v.Sky)
            : v.Icon("airpods.pro", 14));
        var other = u.Slot(() => (m.LiveTime is not null, m.Radio.IsOn || m.Music.IsPlaying, m.Headphones.Current), v =>
        {
            if (m.LiveTime is not null) return v.Text(() => m.LiveTime?.Text ?? "", 13, 600, () => m.LiveTime?.Running == true ? v.Sky : v.C.Ink2);
            if (m.Radio.IsOn || m.Music.IsPlaying)
            {
                var e = new Equalizer();
                v.Live(() => (v.Sky, m.Radio.State != RadioState.Connecting), x => e.Update(x.Sky, x.Item2));
                return e;
            }
            if (m.Headphones.Current is not { } d) return null;
            return d.Battery is { } b ? v.Ring(() => b / 100.0, () => b > 20 ? v.C.Good : v.C.Bad, 3).Size(19, 19) : v.Icon("checkmark", 13, v.C.Good);
        });
        return Ui.H(0, side, Ui.Spacer(), other).Margin(12, 0, 12, 0);
    }

    public static UIElement Alert(Ui u, IslandAlert a)
    {
        var color = a.Color is { } c ? Palette.Hex(c) : u.Sky;
        return Ui.H(8, Moving(u, a.Symbol, a.Motion, color, 14), u.Text(a.Title, 13, 600), Ui.Spacer(),
            a.DetailSymbol is { } s ? u.Icon(s, 13, color) : a.Detail.Length == 0 ? null : u.Text(a.Detail, 13, 600, a.Color is null ? u.C.Ink2 : color)).Margin(16, 0, 16, 0);
    }

    /// <summary>The companion's icon with the motion chosen in settings.</summary>
    public static FrameworkElement Moving(Ui u, string symbol, Motion? motion, Brush color, double size)
    {
        var e = u.Icon(symbol, size, color);
        if (motion is not { } k || Ui.ReducesMotion) return e;
        var (move, turn, zoom) = (new TranslateTransform(), new RotateTransform(), new ScaleTransform());
        e.RenderTransformOrigin = new(0.5, 0.5);
        e.RenderTransform = new TransformGroup { Children = { zoom, turn, move } };
        void Go(Animatable t, DependencyProperty p, double[] values, double step)
        {
            var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(step * values.Length) };
            for (var i = 0; i < values.Length; i++) a.KeyFrames.Add(new EasingDoubleKeyFrame(values[i], TimeSpan.FromSeconds(step * i), new SineEase { EasingMode = EasingMode.EaseInOut }));
            Timeline.SetDesiredFrameRate(a, 40);
            t.BeginAnimation(p, a);
        }
        switch (k)
        {
            case Motion.Bounce: Go(move, TranslateTransform.YProperty, [0, -4, 0, -2, 0], 0.26); break;
            case Motion.Shake: Go(turn, RotateTransform.AngleProperty, [0, 14, 0, -14, 0], 0.16); break;
            default:
                double[] v = k == Motion.Pulse ? [1, 1.18, 1, 1.18, 1] : [1, 1.25, 1.05, 1.2, 1, 1];
                Go(zoom, ScaleTransform.ScaleXProperty, v, 0.26); Go(zoom, ScaleTransform.ScaleYProperty, v, 0.26);
                break;
        }
        return e;
    }

    // Open

    public static UIElement Open(Ui u)
    {
        var m = u.M;
        return Ui.Z(new Landscape(u),
            u.Slot(() => m.Tab, v => m.Tab switch
            {
                Tab.Home => Home(v), Tab.Prayer => PrayerPage(v), Tab.Media => Media(v), Tab.Focus => Focus(v),
                Tab.Calendar => Ground(v, CalendarPage(v)), Tab.Camera => Ground(v, CameraPage(v)), Tab.Games => Ground(v, Games(v)),
                Tab.Files or Tab.Clipboard => Ground(v, FilesPage(v)), _ => Ground(v, ToolsPage(v)),
            }, true),
            Nav(u));
    }

    /// <summary>The room under a raised horizon.</summary>
    public static FrameworkElement Ground(Ui u, UIElement content) => new Border { Child = content, Padding = new(26, u.M.Scene.Horizon + 12, 26, 16) };

    private static readonly Tab[] First = [Tab.Home, Tab.Prayer, Tab.Calendar, Tab.Media, Tab.Focus], Second = [Tab.Files, Tab.Camera, Tab.Games, Tab.Tools];

    private static FrameworkElement Nav(Ui u)
    {
        var m = u.M;
        FrameworkElement Word(Tab t) => u.Slot(() => (m.Tab.Word() == t, t == Tab.Files ? m.Prefs.Files.Count : 0, m.Tab.Word() == t ? Accent() : null), v =>
        {
            var on = m.Tab.Word() == t;
            var ink = on ? v.C.OnAccent : v.C.Ink2;
            var b = v.Tap(Ui.H(4, v.Text(t.Title(), 13, on ? 700 : 500, ink), t == Tab.Files && m.Prefs.Files.Count > 0 ? v.Text(m.Prefs.Files.Count.ToString(), 10.5, 700, on ? v.C.OnAccent : v.Sky) : null), () =>
            {
                // From the week or a reading, the word leads back to today.
                if (t == Tab.Home) { m.ShowsWeek = false; m.Reading = null; }
                m.Tab = t;
            });
            b.Size(62, 23).Radius = new(11.5);
            b.SetFill(on ? v.Sky : Palette.Clear);
            if (!on) b.HoverFill = v.C.Raised;
            return b.Margin(2, 0, 2, 0);
        });
        Brush? Accent() => u.Sky;
        var battery = u.If(() => m.Battery.Percent is not null, v =>
        {
            Brush Color() => m.Battery.IsPluggedIn ? v.C.Good : m.Battery.Percent <= 20 ? v.C.Bad : v.C.Ink2;
            return Ui.H(4, v.Icon(() => m.Battery.IsPluggedIn ? "battery.100percent.bolt" : m.Battery.Percent switch { > 60 => "battery.75percent", > 20 => "battery.50percent", _ => "battery.25percent" }, 13, Color),
                v.Text(() => Isolate($"{m.Battery.Percent}%"), 11.5, 600, Color)).Margin(0, 0, 6, 0);
        });
        var strip = Ui.H(0,
            Ui.H(0, [.. First.Select(Word)]).Margin(20, 0, 0, 0),
            Ui.Spacer(),
            u.If(() => m.LiveTime is not null, v => v.Text(() => m.LiveTime?.Text ?? "", 13, 700, () => m.LiveTime?.Running == true ? v.Sky : v.C.Ink2)),
            Ui.Spacer(),
            Ui.H(0, [.. Second.Select(Word), new Border { Width = 14 }, battery,
                u.IconButton(() => m.IsPinned ? "pin.fill" : "pin", () => m.IsPinned ? "فك التثبيت" : "ثبّته مفتوح", () => m.IsPinned = !m.IsPinned, 12, 26, () => m.IsPinned ? u.Sky : u.C.Ink2),
                u.IconButton("gearshape.fill", "الإعدادات", () => m.OpenSettings(SettingsPage.General), 12, 26, u.C.Ink2)]).Margin(0, 0, 14, 0));
        strip.Height = m.Notch.Height + 2;
        return strip.Top();
    }
}
