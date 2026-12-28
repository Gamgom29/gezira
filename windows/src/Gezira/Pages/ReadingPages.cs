using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Threading;

namespace Gezira;

public static partial class Pages
{
    /// <summary>One quiet line in the sky: the adhkar when it is their time, else the verse of the day, and its hadith from Asr on.</summary>
    private static UIElement ReadingLine(Ui u)
    {
        var m = u.M;
        return u.Slot(() => (SunIsLeft: m.Scene.X < m.OpenSize.Width / 2, m.IsIftarTime, m.DueAdhkar, m.Now < m.Schedule.Today[Prayer.Asr], m.Today, m.Prefs.Look), v =>
        {
            // The sky is bright near the horizon, so the words bring their own shade.
            Tap Line(string text, Action act, string? symbol = null, Brush? color = null, bool quran = false)
            {
                var t = v.Text(text, quran ? 14.5 : 13.5, 500, color);
                if (quran) { t.FontFamily = Ui.Quran; t.FontWeight = FontWeights.Normal; }
                var b = v.Tap(Ui.H(6, symbol is null ? null : v.Icon(symbol, 11, color), t), act, "افتح التفسير والشرح");
                AutomationProperties.SetName(b, text);
                b.Height = 28; b.Padding = new(11, 0, 11, 0); b.Radius = new(14); b.MaxWidth = 700;
                b.SetFill(m.Prefs.Look == Look.Sky ? Palette.Hex(0, 0.34) : v.C.Raised);
                return b;
            }
            UIElement[] lines = m.IsIftarTime ? [Line(Readings.All.Iftar.Text, () => m.Read(ReadingPage.Iftar), FastPhase.Fasting.Symbol(), v.Sky)]
                : m.DueAdhkar is { } set ? [Line(set.Name(), () => m.Read(new(set)), "book.closed.fill", v.Sky), Line("آية وحديث اليوم", () => m.Read(ReadingPage.Daily))]
                : m.Now < m.Schedule.Today[Prayer.Asr] ? [Line(Readings.All.VerseOn(m.Now).Text, () => m.Read(ReadingPage.Daily), quran: true)]
                : [Line(m.HadithOfTheDay.Title, () => m.Read(ReadingPage.Daily))];
            // On the side the sun is not.
            var row = Ui.H(8, lines);
            return m.Scene.X < m.OpenSize.Width / 2 ? row.Start() : row.End();
        });
    }

    private static UIElement ReadingView(Ui u, ReadingPage page)
    {
        var m = u.M;
        return Ui.V(12,
            Ui.H(8, u.Segments(ReadingPage.All(m.RamadanDay is not null || page.IsIftar), () => page, p => m.Reading = p, p => p.Title), Ui.Spacer(), u.Pill("النهارده", () => m.Reading = null, size: 12)),
            (page.IsIftar ? Iftar(u) : page.Set is { } set ? Adhkar(u, set) : Daily(u)).Grow());
    }

    private static TextBlock Words(Ui u, string text, double size, int weight, double line, Brush? color = null, bool quran = false)
    {
        var t = u.Text(text, size, weight, color).Wrap();
        t.TextTrimming = TextTrimming.None;
        if (quran) { t.FontFamily = Ui.Quran; t.FontWeight = FontWeights.Normal; }
        t.LineHeight = size * line;
        return t;
    }

    private static FrameworkElement Source(Ui u, string text, string link, string copies)
    {
        var words = u.Text("المصدر: \u202B" + text + "\u202C", 11.5, 400, u.C.Ink2);
        words.TextDecorations = TextDecorations.Underline;
        return Ui.H(8, u.Tap(words, () => Web.Open(link), link), u.IconButton("doc.on.doc", "انسخ النص", () => { u.M.Clips.Write(copies); u.M.Show(new("checkmark", "النص اتنسخ") { Sound = false, Color = AppModel.Good }, 2); }, 11, 22, u.C.Ink2));
    }

    private static FrameworkElement Daily(Ui u)
    {
        var m = u.M;
        FrameworkElement Column(string text, bool quran, string note, string heading, string detail, string source, string link)
        {
            var more = Words(u, "", 13.5, 400, 1.75, u.C.Ink2);
            more.Inlines.Add(new Run(heading + ": ") { FontWeight = FontWeights.SemiBold });
            more.Inlines.Add(new Run(detail));
            return Ui.V(6, Ui.Scroll(Ui.V(7, Words(u, text, quran ? 22 : 16, 500, quran ? 1.85 : 1.75, quran: quran), u.Text(note, 12.5, 600, u.Sky).Wrap(), more)).Grow(), Source(u, source, link, $"{text}\n{note}"));
        }
        var (v, h) = (Readings.All.VerseOn(m.Now), m.HadithOfTheDay);
        return Ui.H(24,
            Column(v.Text, true, v.Reference, "التفسير الميسر", v.Meaning, $"QuranEnc.com، نسخة {Readings.All.TafsirVersion}", v.Link).Tall().Grow(), u.Rule(),
            Column(h.Text, false, $"{h.From}، {h.Grade}", "الشرح", h.Explanation, $"HadeethEnc.com، بتاريخ {Readings.All.Fetched}", h.Link).Tall().Grow());
    }

    private static FrameworkElement Iftar(Ui u)
    {
        var d = Readings.All.Iftar;
        var h = Readings.All.Find(d.Hadith)!;
        return Ui.V(6, Ui.Scroll(Ui.V(9, Words(u, d.Text, 27, 500, 1.6), u.Text($"{h.From}، {h.Grade}", 12.5, 600, u.Sky), Words(u, h.Text, 14.5, 500, 1.75), Words(u, h.Explanation, 13.5, 400, 1.75, u.C.Ink2))).Grow(),
            Source(u, $"HadeethEnc.com، بتاريخ {Readings.All.Fetched}", h.Link, d.Text));
    }

    /// <summary>One dhikr at a time. Tapping it or the ring counts, and the last tap brings the next one.</summary>
    private static FrameworkElement Adhkar(Ui u, DhikrSet set)
    {
        var m = u.M;
        var all = Readings.All[set];
        int? chosen = null;
        var showsHadith = false;
        string Key() => m.DhikrKey(set);
        int? At() => chosen ?? m.Records.NextDhikr(Key(), all, m.Today);
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        wait.Tick += (_, _) => { wait.Stop(); chosen = null; showsHadith = false; m.Notify(); };
        u.Done(wait.Stop);

        void Count(int i)
        {
            m.Say(set, i);
            // Leave the full ring up for a moment, then go to the next one still to be said.
            if (m.Records.DhikrCount(Key(), i, m.Today) < all[i].Times) return;
            chosen = i;
            wait.Stop(); wait.Start();
        }
        void Go(int i) { wait.Stop(); chosen = i; showsHadith = false; }

        return u.Slot(() => (At(), showsHadith, Key()), v =>
        {
            if (At() is not { } i)
                return Ui.V(10, v.Text("خلّصت " + set.Name(), 24, 700).CenterX(), v.Text("ربنا يتقبل", 15, 400, v.C.Ink2).CenterX(), v.Pill("من الأول", () => m.Edit(r => r.RestartDhikr(Key())), size: 12).CenterX()).Center();
            var d = all[i];
            var h = Readings.All.Find(d.Hadith);
            int Said() => m.Records.DhikrCount(Key(), i, m.Today);
            var size = d.Text.Length > 330 ? 17 : d.Text.Length > 150 ? 19 : 25;
            FrameworkElement words = showsHadith && h is not null
                ? Ui.V(8, Words(v, h.Text, 14.5, 500, 1.75), Words(v, h.Explanation, 13, 400, 1.75, v.C.Ink2))
                : Words(v, d.Text, size, 500, d.IsQuran ? 1.85 : 1.65, quran: d.IsQuran);
            // A short one sits level with the ring.
            words.VerticalAlignment = VerticalAlignment.Center;
            var scroll = Ui.Scroll(words);
            var area = new Border { Background = Palette.Clear, Child = scroll };
            area.MouseLeftButtonUp += (_, _) => { if (!showsHadith) { Count(i); m.Notify(); } };
            var ring = v.Tap(Ui.Z(v.Ring(() => (double)Said() / d.Times, () => v.Sky), v.Slot(() => Said(), w => Said() >= d.Times ? w.Icon("checkmark", 30, w.Sky).Center()
                : Ui.V(-6, w.Text(Said().ToString(), 32, 700).CenterX(), w.Text($"من {d.Times}", 12, 400, w.C.Ink2).CenterX()).Center())), () => Count(i)).Size(108, 108);
            ring.HorizontalContentAlignment = HorizontalAlignment.Stretch; ring.VerticalContentAlignment = VerticalAlignment.Stretch;
            AutomationProperties.SetName(ring, d.Text);
            v.Live(Said, n => AutomationProperties.SetItemStatus(ring, $"{n} من {d.Times}"));
            return Ui.H(26,
                Ui.V(8, area.Grow(), h is null ? null : Ui.H(14,
                    v.Pill(showsHadith ? "ارجع للذكر" : "الحديث وشرحه", () => showsHadith = !showsHadith, size: 12), v.Text($"{h.From}، {h.Grade}", 12.5, 600, v.Sky).Grow(),
                    Source(v, d.IsQuran ? "QuranEnc.com، HadeethEnc.com" : $"HadeethEnc.com، بتاريخ {Readings.All.Fetched}", h.Link, d.Text))).Tall().Grow(),
                Ui.V(10, ring.CenterX(), Ui.H(4,
                    v.IconButton("chevron.right", "اللي قبله", () => Go(i - 1)).With(b => b.IsEnabled = i > 0), v.Text(Isolate($"{i + 1} / {all.Length}"), 12.5, 600).Size(50).With(t => t.TextAlignment = TextAlignment.Center),
                    v.IconButton("chevron.left", "اللي بعده", () => Go(i + 1)).With(b => b.IsEnabled = i < all.Length - 1)).CenterX()).Size(130));
        });
    }
}
