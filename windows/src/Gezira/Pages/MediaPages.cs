using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Gezira;

public static partial class Pages
{
    public static UIElement Media(Ui u) => u.Slot(() => u.M.Media, v => v.M.Media switch { MediaPage.Music => Music(v), MediaPage.Radio => RadioPage(v), _ => YouTubePage(v) }, true);

    private static FrameworkElement Switch(Ui u) => u.Segments(Enum.GetValues<MediaPage>(), () => u.M.Media, p => u.M.Media = p, p => p.Title());

    private static FrameworkElement Transport(Ui u, Func<bool> playing, Func<bool>? stops, double big, Action previous, Action toggle, Action next)
    {
        var play = u.Tap(u.Icon(() => playing() ? stops?.Invoke() == true ? "stop.fill" : "pause.fill" : "play.fill", big * 0.4, () => u.C.OnAccent), toggle, "تشغيل أو إيقاف").Size(big, big);
        play.Radius = new(big / 2);
        play.SetFill(u.C.Ink);
        return Ui.H(big * 0.4, u.IconButton("backward.end.fill", "السابق", previous, big * 0.36, big * 0.75), play, u.IconButton("forward.end.fill", "التالي", next, big * 0.36, big * 0.75)).Ltr();
    }

    private static FrameworkElement Volume(Ui u, Func<double> get, Action<double> set, string label) =>
        Ui.H(9, u.Icon("speaker.fill", 11, u.C.Ink2), u.Slider(get, set, label).Grow(), u.Icon("speaker.wave.3.fill", 11, u.C.Ink2)).Ltr();

    /// <summary>The radio when it is on, otherwise the current song, in the row at the bottom of the day.</summary>
    private static UIElement NowPlaying(Ui u)
    {
        var m = u.M;
        return u.Slot(() => m.Radio.IsOn ? 1 : m.Music.Current is not null ? 2 : 0, v =>
        {
            if (!m.Radio.IsOn && m.Music.Current is null) return null;
            var radio = m.Radio.IsOn;
            var name = v.Text(() => radio ? m.Radio.Station.Name : m.Music.Current?.Title ?? "", 12.5, 600);
            name.MaxWidth = 110;
            return Ui.H(4,
                v.Tap(Ui.H(7, radio ? StationArt(v, 28) : v.Artwork(() => m.Music.Artwork, 28, 7), name), () => { m.Media = radio ? MediaPage.Radio : MediaPage.Music; m.Tab = Tab.Media; }),
                v.IconButton(() => radio ? "stop.fill" : m.Music.IsPlaying ? "pause.fill" : "play.fill", () => "تشغيل أو إيقاف", () => { if (radio) m.Radio.Toggle(); else m.Music.PlayPause(); }, 12, 26));
        });
    }

    /// <summary>The song is the day: the sun is where it has got to.</summary>
    private static UIElement Music(Ui u)
    {
        var m = u.M;
        var line = m.Scene.Horizon;
        var music = m.Music;
        MusicService.Track T() => music.Current!;
        double Position() => m.Scrub is { } s ? s * T().Duration : T().At(m.Now);
        return u.Slot(() => (music.Current is null, music.Current?.Duration > 0, music.Current?.CanSeek), v =>
        {
            if (music.Current is null)
                return Ui.H(16, Ui.V(10, Hero(v, () => "مفيش حاجة شغالة", () => "شغّل أي حاجة على Spotify أو المتصفح أو أي مشغّل وهتظهر هنا", 28)).Top(), Ui.Spacer(), Switch(v).Top()).Margin(30, m.Notch.Height + 14, 30, 0).Top();
            var top = Ui.H(16, v.Artwork(() => music.Artwork, 104, 16).Top(),
                Hero(v, () => music.Current?.Title ?? "", () => music.Current is { } t ? t.Artist.Length > 0 ? $"{t.Artist} · {t.Player}" : t.Player : "", 26).Margin(0, 8, 0, 0).Top().Grow(), Switch(v).Top()).Margin(30, m.Notch.Height + 14, 30, 0).Top();
            FrameworkElement Time(Func<string> text) => v.Text(text, 12, 500, () => v.C.Ink2).Ltr();
            var bottom = Ui.H(30,
                LyricLines(v, Position).Tall().Grow(),
                Ui.V(12, Transport(v, () => music.IsPlaying, null, 46, music.Previous, music.PlayPause, music.Next).CenterX(), Volume(v, () => music.Volume, music.SetVolume, "صوت الجهاز")).Size(230).Top(),
                Players(v).Tall().Grow()).Size(double.NaN, 104).Margin(34, line + 34, 34, 0).Top();
            if (T().Duration <= 0) return Ui.Z(top, bottom);
            return Ui.Z(top,
                T().CanSeek ? new Scrubber(v, () => Position() / Math.Max(1, music.Current?.Duration ?? 1), f => music.Seek(f * T().Duration), "مكان التشغيل").Margin(0, line - 17, 0, 0).Top() : null,
                Ui.H(0, Time(() => music.Current is null ? "" : Countdown.Format(Math.Floor(Position()))), Ui.Spacer(), Time(() => music.Current is null ? "" : "-" + Countdown.Format(Math.Max(0, T().Duration - Position())))).Ltr().Margin(SceneLayout.Margin, line + 8, SceneLayout.Margin, 0).Top().With(e => e.IsHitTestVisible = false),
                bottom);
        });
    }

    private static FrameworkElement LyricLines(Ui u, Func<double> position)
    {
        var m = u.M;
        return u.Slot(() => m.Music.Lyrics, v =>
        {
            var lines = m.Music.Lyrics;
            if (lines.Count == 0) return v.Text("مفيش كلمات متزامنة للمقطع ده", 12.5, 400, v.C.Ink2).Top();
            int? At() => m.Music.Current is null ? null : Lyrics.Index(lines, position());
            var rows = lines.Select((l, i) =>
            {
                var t = v.Text(l.Text, 13, 500, v.C.Ink2).Wrap();
                v.Live(() => (At() == i, v.Sky), s => { t.FontSize = s.Item1 ? 17 : 13; t.FontWeight = s.Item1 ? FontWeights.Bold : FontWeights.Medium; t.Foreground = s.Item1 ? s.Sky : v.C.Ink2; });
                var b = v.Tap(t, () => m.Music.Seek(l.Time));
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                return b;
            }).ToArray();
            var scroll = Ui.Scroll(Ui.V(8, rows));
            scroll.OpacityMask = Landscape.Gradient([Colors.Transparent, Colors.Black, Colors.Black, Colors.Transparent], [0, 0.18, 0.82, 1]);
            var offset = new Follower(scroll);
            void Center(bool animates)
            {
                if (At() is not { } i || !scroll.IsLoaded && animates) return;
                scroll.UpdateLayout();
                var y = rows[i].TranslatePoint(default, (UIElement)scroll.Content).Y + rows[i].ActualHeight / 2 - scroll.ViewportHeight / 2;
                offset.Go(Math.Clamp(y, 0, scroll.ScrollableHeight), animates);
            }
            scroll.Loaded += (_, _) => Center(false);
            v.OnChange(At, _ => Center(true));
            return scroll;
        });
    }

    /// <summary>A scroll position that can be animated.</summary>
    private sealed class Follower(ScrollViewer s) : UIElement
    {
        private static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(Follower), new PropertyMetadata(0.0, (d, e) => ((Follower)d).Scroll((double)e.NewValue)));
        private void Scroll(double v) => s.ScrollToVerticalOffset(v);
        public void Go(double to, bool animates)
        {
            if (animates && !Ui.ReducesMotion) BeginAnimation(AtProperty, new DoubleAnimation(s.VerticalOffset, to, TimeSpan.FromSeconds(0.3)) { EasingFunction = new CubicEase() });
            else { BeginAnimation(AtProperty, null); s.ScrollToVerticalOffset(to); }
        }
    }

    /// <summary>Everything on the computer that can play. The one that is on shows by itself; a tap picks another.</summary>
    private static FrameworkElement Players(Ui u)
    {
        var m = u.M;
        return u.Slot(() => string.Join('|', m.Music.Sources.Select(s => s.Id + s.Title + s.IsPlaying)) + m.Music.Current?.Player, v => Ui.V(5, [v.Text("المشغّلات", 12.5, 700),
            .. m.Music.Sources.Take(3).Select(s =>
            {
                var on = s.Name == m.Music.Current?.Player;
                var b = v.Tap(Ui.H(7, v.Icon(s.IsPlaying ? "play.fill" : "pause.fill", 9, on ? v.Sky : v.C.Ink2), v.Text(s.Name, 12.5, on ? 700 : 500, on ? v.Sky : v.C.Ink), v.Text(s.Title, 12, 400, v.C.Ink2).Grow()), () => m.Music.Choose(s.Id));
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                return (UIElement)b.Size(double.NaN, 24);
            })]));
    }

    // Radio

    private static FrameworkElement StationArt(Ui u, double side)
    {
        var country = u.Text(() => u.M.Radio.Station.Country, side * 0.13, 700, () => Brushes.White).CenterX();
        return new Border
        {
            Width = side, Height = side, CornerRadius = new(side * 0.24), Background = Landscape.Gradient([Palette.Rgb(0x2B2A66), Palette.Rgb(0x5A4FB0)], [0, 1]),
            Child = Ui.V(2, u.Icon("book.closed.fill", side * 0.38, Brushes.White), side > 50 ? country : null).Center(),
        };
    }

    private static UIElement RadioPage(Ui u)
    {
        var m = u.M;
        var r = m.Radio;
        var line = m.Scene.Horizon;
        var status = u.Slot(() => r.State, v => r.State switch
        {
            RadioState.Playing => Ui.H(6, new Ellipse { Width = 8, Height = 8, Fill = v.C.Bad }, v.Text("مباشر", 15)),
            RadioState.Connecting => v.Text("بيوصّل…", 15, 500, v.C.Ink2), RadioState.Failed => v.Text("المحطة مش بترد دلوقتي", 15, 500, v.C.Bad), _ => v.Text("اضغط تشغيل", 15, 500, v.C.Ink2),
        });
        FrameworkElement Row(Station s) => u.Slot(() => (r.Station == s, r.IsOn, r.State, u.Sky), v =>
        {
            var on = r.Station == s;
            Equalizer? bars = on && r.IsOn ? new() : null;
            bars?.Update(v.Sky, r.State == RadioState.Playing);
            var b = v.Tap(Ui.H(9, v.Text(s.Name, 13, on ? 700 : 500, on ? v.Sky : v.C.Ink), v.Text(s.Country, 11, 400, v.C.Ink2).Grow(), bars), () => { r.Select(s, true); m.Set(p => p.Station = s.Id); });
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Height = 32; b.Padding = new(12, 0, 10, 0); b.Radius = new(16);
            b.SetFill(on ? v.C.Raised : Palette.Clear);
            if (!on) b.HoverFill = v.C.Card;
            return b.Margin(0, 0, 10, 4);
        });
        return Ui.Z(
            Ui.H(16, StationArt(u, 84).Top(), Ui.V(4, u.Text(() => r.Station.Name, 28, 700).Start(), status.Start()).Margin(0, 6, 0, 0).Top().Grow(), Switch(u).Top()).Margin(30, m.Notch.Height + 14, 30, 0).Top(),
            Ui.H(34, Ui.Cells(2, Station.All.Select(Row)).Top().Grow(),
                Ui.V(14, Transport(u, () => r.IsOn, () => true, 46, () => r.Step(-1), r.Toggle, () => r.Step(1)).CenterX(), Volume(u, () => r.Volume, v => { r.Volume = v; m.Set(p => p.RadioVolume = v); }, "صوت الإذاعة")).Size(230)).Margin(26, line + 16, 26, 0).Top());
    }

    // YouTube

    private static UIElement YouTubePage(Ui u)
    {
        var m = u.M;
        var y = m.Youtube;
        var field = u.Field("دوّر في يوتيوب أو حط لينك الفيديو واضغط Enter", b => { if (b.Text.Trim().Length == 0) return; y.Submit(b.Text); m.IsPinned = true; b.Text = ""; }, out _, height: 28, size: 12.5);
        var bar = Ui.H(6,
            u.If(() => y.IsBrowsing, v => Ui.H(4, v.IconButton("chevron.right", "رجوع", y.Back).With(b => v.Live(() => y.CanGoBack, on => b.IsEnabled = on)), v.IconButton("house.fill", "الفيديوهات", () => { y.GoHome(); m.IsPinned = false; }))),
            field.Grow(), u.IconButton("safari", "افتح في المتصفح", y.OpenInBrowser), Switch(u));
        return Ui.V(8, bar, u.Slot(() => y.IsBrowsing, v => y.IsBrowsing ? WebHost.Page(v) : Feed(v)).Grow(), Ui.H(0, Grip(u, -1), Ui.Spacer(), Grip(u, 1)))
            .Margin(26, m.Scene.Horizon + 10, 26, 6);
    }

    private static UIElement Feed(Ui u)
    {
        var m = u.M;
        var y = m.Youtube;
        return u.Slot(() => string.Join('|', m.Prefs.Channels.Select(c => c.Topic).Distinct()), v => Ui.V(9,
            Ui.H(5, Ui.Scroll(v.Segments<string?>([null, .. m.Prefs.Channels.Select(c => c.Topic).Distinct()], () => y.Topic, t => y.Topic = t, t => t ?? "الكل"), horizontal: true).Grow(),
                v.IconButton("arrow.clockwise", "حدّث", () => y.LoadHome(m.Prefs.Channels, true)), v.IconButton("plus", "ضيف قناة", () => m.OpenSettings(SettingsPage.Youtube))),
            v.Slot(() => (y.Videos, y.Topic, y.IsLoading, y.LoadFailed, Columns: (int)(m.OpenSize.Width / 200)), w =>
            {
                var shown = y.Videos.Where(x => y.Topic is null || x.Topic == y.Topic).Take(60).ToList();
                if (shown.Count == 0) return w.Text(y.IsLoading ? "بيجيب الفيديوهات…" : y.LoadFailed ? "مقدرتش أوصل ليوتيوب. اتأكد من النت وحدّث." : "مفيش فيديوهات هنا. ضيف قناة من علامة +.", 13, 500, w.C.Ink2).Center();
                return Ui.Scroll(Ui.Cells((int)(m.OpenSize.Width / 200), shown.Select(x => Tile(w, x.Video))).Top().Margin(-5, 0, -5, 0));
            }).Grow()));
    }

    private static UIElement Tile(Ui u, YouTubeVideo video)
    {
        var y = u.M.Youtube;
        var brush = new ImageBrush { Stretch = Stretch.UniformToFill };
        u.Live(() => y.Picture(video), i => brush.ImageSource = i);
        var play = new Border { Width = 38, Height = 38, CornerRadius = new(19), Background = Palette.Hex(0, 0.65), Child = u.Icon("play.fill", 15, Brushes.White).Center(), Visibility = Visibility.Collapsed }.Center();
        var picture = new Border { CornerRadius = new(9), Background = u.C.Raised, Child = new Border { CornerRadius = new(9), Background = brush, Child = play, FlowDirection = FlowDirection.LeftToRight } };
        picture.SizeChanged += (_, e) => { if (e.WidthChanged) picture.Height = e.NewSize.Width * 9 / 16; };
        var title = u.Text(video.Title, 12, 600).Wrap();
        title.MaxHeight = 36;
        var t = u.Tap(Ui.V(4, picture, title, u.Text(video.Channel, 10.5, 400, u.C.Ink2)), () => u.M.Watch(video.Watch));
        t.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        t.VerticalContentAlignment = VerticalAlignment.Top;
        t.MouseEnter += (_, _) => play.Visibility = Visibility.Visible;
        t.MouseLeave += (_, _) => play.Visibility = Visibility.Collapsed;
        return t.Margin(5, 0, 5, 14);
    }

    /// <summary>Drag either bottom corner to resize. The island stays centred, so each side moves by the same amount.</summary>
    private static FrameworkElement Grip(Ui u, int side)
    {
        var m = u.M;
        var g = new Border { Width = 34, Height = 14, CornerRadius = new(7), Background = u.C.Raised, Cursor = side < 0 ? Cursors.SizeNESW : Cursors.SizeNWSE, Child = new Border { Width = 14, Height = 2.5, CornerRadius = new(1.25), Background = u.C.Ink2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        Ui.Label(g, "اسحب وغيّر الحجم");
        Native.POINT from = default;
        Size size = default;
        g.MouseLeftButtonDown += (_, _) => { from = Native.Cursor; size = m.OpenSize; g.CaptureMouse(); };
        g.MouseMove += (_, _) =>
        {
            if (!g.IsMouseCaptured) return;
            var to = Native.Cursor;
            var scale = VisualTreeHelper.GetDpi(g).DpiScaleX;
            // The leading side is the right one here, so its handle grows the island by moving right.
            m.Set(p =>
            {
                p.YoutubeWidth = Math.Min(m.Screen.Width - 80, Math.Max(1040, size.Width - side * (to.X - from.X) / scale * 2));
                p.YoutubeHeight = Math.Min(m.Screen.Height - 150, Math.Max(400, size.Height + (to.Y - from.Y) / scale));
            });
        };
        g.MouseLeftButtonUp += (_, _) => g.ReleaseMouseCapture();
        return g;
    }
}
