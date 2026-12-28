using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace Gezira;

public sealed class SettingsWindow : Window
{
    private readonly AppModel m;
    private readonly Ui u;
    private SettingsPage page;

    private static string NameOf(SettingsPage p) => p switch
    {
        SettingsPage.General => "عام", SettingsPage.Connections => "الربط", SettingsPage.Clock => "الساعة", SettingsPage.Worship => "العبادات", SettingsPage.Habits => "العادات",
        SettingsPage.History => "السجل", SettingsPage.Companion => "الرفيق", _ => "يوتيوب",
    };
    private static string Symbol(SettingsPage p) => p switch
    {
        SettingsPage.General => "gearshape.fill", SettingsPage.Connections => "link", SettingsPage.Clock => "clock.fill", SettingsPage.Worship => "moon.stars.fill", SettingsPage.Habits => "checkmark.seal.fill",
        SettingsPage.History => "chart.bar.fill", SettingsPage.Companion => "heart.fill", _ => "play.rectangle.fill",
    };

    public SettingsWindow(AppModel model)
    {
        m = model;
        u = new(m, Palette.Dark);
        Title = "إعدادات جزيرة";
        (Width, Height, MinWidth, MinHeight) = (840, 660, 760, 480);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Ui.Font;
        FlowDirection = FlowDirection.RightToLeft;
        Background = Palette.Hex(0x17181C);
        Foreground = u.C.Ink;
        UseLayoutRounding = true;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/Gezira.ico"));
        Content = Root(u, () => page, p => page = p);
        void Refresh() => u.Refresh();
        m.Updated += Refresh;
        Closed += (_, _) => { m.Updated -= Refresh; u.Close(); };
        // A click beside a field ends typing in it.
        MouseDown += (_, _) => Keyboard.ClearFocus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var on = 1;
        _ = Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4);
    }

    public void Show(SettingsPage p)
    {
        page = p;
        m.Notify();
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public static FrameworkElement Root(Ui u, Func<SettingsPage> page, Action<SettingsPage> go)
    {
        FrameworkElement Item(SettingsPage p) => u.Slot(() => page() == p, v =>
        {
            var on = page() == p;
            var b = v.Tap(Ui.H(9, new Border { Width = 18, Child = v.Icon(Symbol(p), 13, on ? v.C.Ink : v.C.Ink2) }, v.Text(NameOf(p), 13, on ? 700 : 500)), () => go(p)).Size(double.NaN, 34);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(10, 0, 10, 0); b.Radius = new(9);
            b.SetFill(on ? v.C.Raised : Palette.Clear);
            if (!on) b.HoverFill = v.C.Card;
            AutomationProperties.SetItemStatus(b, on ? "متحدد" : "");
            return b;
        });
        var side = new Border { Width = 170, Background = Palette.Hex(0x101115), Padding = new(10, 16, 10, 10), Child = Ui.V(3, [.. Enum.GetValues<SettingsPage>().Select(Item)]).Top() };
        return Ui.H(0, side.Tall(), u.Slot(page, v => Ui.Scroll(Ui.V(20, [v.Text(NameOf(page()), 21, 700).Start(), .. Build(v, page())]).Margin(28, 20, 28, 28), shows: true), true).Tall().Grow());
    }

    private static IEnumerable<UIElement?> Build(Ui u, SettingsPage p) => p switch
    {
        SettingsPage.General => General(u), SettingsPage.Connections => Connections(u), SettingsPage.Clock => Clock(u), SettingsPage.Worship => Worship(u), SettingsPage.Habits => Habits(u),
        SettingsPage.History => History(u), SettingsPage.Companion => Friend(u), _ => Channels(u),
    };

    // Pieces of a form

    private static FrameworkElement Section(Ui u, string title, string? note, params UIElement?[] rows)
    {
        var all = rows.OfType<UIElement>().ToList();
        var list = Ui.V(0);
        for (var i = 0; i < all.Count; i++)
        {
            if (i > 0) list.Children.Add(new Border { Height = 1, Background = Palette.Hex(0xFFFFFF, 0.06) });
            list.Children.Add(new Border { Child = all[i], Padding = new(14, 10, 14, 10) });
        }
        return Ui.V(7, title.Length == 0 ? null : u.Text(title, 13, 700, u.C.Ink2).Start(), new Border { Background = Palette.Hex(0x212329), CornerRadius = new(12), Child = list }, note is null ? null : u.Text(note, 11.5, 400, u.C.Ink2).Wrap());
    }

    private static FrameworkElement Row(Ui u, string text, string? detail, UIElement control) =>
        Ui.H(14, Ui.V(1, u.Text(text), detail is null ? null : u.Text(detail, 11, 400, u.C.Ink2).Wrap()).Grow(), control);

    private static FrameworkElement Choice<T>(Ui u, IReadOnlyList<T> items, Func<T> get, Action<T> set, Func<T, string> name) =>
        new Border { Background = Palette.Hex(0x17181C), CornerRadius = new(15), Padding = new(2), Child = u.Segments(items, get, set, name), HorizontalAlignment = HorizontalAlignment.Left };

    private static FrameworkElement Menu<T>(Ui u, IReadOnlyList<T> items, Func<T> get, Action<T> set, Func<T, string> name)
    {
        var popup = new Popup { StaysOpen = false, Placement = PlacementMode.Bottom, AllowsTransparency = true };
        var words = Ui.H(8, u.Text(() => name(get()), 12.5, 600), u.Text("▾", 11, 400, u.C.Ink2));
        var b = u.Tap(words, () =>
        {
            // The list is only as fresh as this moment, which is as long as it is open.
            var v = new Ui(u.M, u.C);
            var rows = items.Select(i =>
            {
                var on = EqualityComparer<T>.Default.Equals(get(), i);
                var r = v.Tap(v.Text(name(i), 12.5, on ? 700 : 500, on ? v.Sky : v.C.Ink), () => { popup.IsOpen = false; set(i); }).Size(double.NaN, 28);
                r.HorizontalContentAlignment = HorizontalAlignment.Left;
                r.Padding = new(12, 0, 12, 0); r.Radius = new(7); r.HoverFill = v.C.Raised;
                return (UIElement)r;
            }).ToArray();
            var scroll = Ui.Scroll(Ui.V(0, rows), shows: true);
            scroll.MaxHeight = 300;
            popup.Child = new Border { Background = Palette.Hex(0x26282F), BorderBrush = Palette.Hex(0xFFFFFF, 0.12), BorderThickness = new(1), CornerRadius = new(10), Padding = new(4), MinWidth = 150, Child = scroll, FlowDirection = FlowDirection.RightToLeft };
            System.Windows.Documents.TextElement.SetFontFamily(popup.Child, Ui.Font);
            popup.IsOpen = true;
        });
        popup.PlacementTarget = b;
        b.Height = 28; b.Padding = new(12, 0, 10, 0); b.Radius = new(8);
        b.SetFill(u.C.Raised);
        return Ui.Z(b, popup).Start();
    }

    private static FrameworkElement Count(Ui u, Func<int> get, Action<int> set, int max, string unit) => Ui.H(4,
        u.IconButton("minus", "قلّل", () => set(Math.Max(1, get() - 1)), 9, 22), u.Text(() => $"{get()} {unit}", 12, 600, () => u.C.Ink2).With(t => { t.MinWidth = 56; t.TextAlignment = TextAlignment.Center; }), u.IconButton("plus", "زوّد", () => set(Math.Min(max, get() + 1)), 9, 22));

    private static UIElement Delete(Ui u, string name, Action act) => u.IconButton("trash", "امسح " + name, act, 12, 26, u.C.Bad);

    private static readonly uint[] Colors12 = [0x5FD08A, 0x4FC3D9, 0x3E8BFF, 0x7B6CFF, 0xB56CFF, 0xFF5C7A, 0xFF6B4A, 0xF2A33A, 0xFFD466, 0xB59A6A, 0xFFFFFF];
    private static FrameworkElement Swatches(Ui u, Func<uint> get, Action<uint> set, bool sky = false)
    {
        UIElement Dot(uint c)
        {
            var ring = new Border { Width = 24, Height = 24, CornerRadius = new(12), BorderThickness = new(2), Child = new Ellipse { Width = 16, Height = 16, Fill = c == 0 ? Landscape.Gradient([Palette.Rgb(0x7B6CFF), Palette.Rgb(0xFF8A5C), Palette.Rgb(0xFFD466)], [0, 0.5, 1]) : Palette.Hex(c) } };
            u.Live(() => get() == c, on => ring.BorderBrush = on ? u.C.Ink : Palette.Clear);
            return u.Tap(ring, () => set(c), c == 0 ? "مع لون السما" : $"#{c:X6}");
        }
        return Ui.H(3, [.. (sky ? Colors12.Prepend(0u) : Colors12).Select(Dot)]);
    }

    // General

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static bool LaunchesAtLogin
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(Log.Name) is string s && s.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase); }
        set { using var k = Registry.CurrentUser.CreateSubKey(RunKey); if (value) k.SetValue(Log.Name, $"\"{Environment.ProcessPath}\" --quiet"); else k.DeleteValue(Log.Name, false); }
    }

    private static IEnumerable<UIElement?> General(Ui u)
    {
        var m = u.M;
        var p = m.Prefs;
        UIElement T(string text, Func<bool> get, Action<Preferences, bool> set, string? detail = null) => u.Toggle(text, get, v => m.Set(x => set(x, v)), detail);
        var launches = LaunchesAtLogin;
        return
        [
            Section(u, "الشكل", null, Row(u, "شكل الجزيرة", null, Choice(u, Enum.GetValues<Look>(), () => p.Look, v => m.Set(x => x.Look = v), v => v.Name())),
                T("خط الأفق تحت الجزيرة", () => p.Horizon, (x, v) => x.Horizon = v),
                T("الصلاة الجاية جوه الجزيرة وهي مقفولة", () => p.ShowsNext, (x, v) => x.ShowsNext = v),
                T("تتسحب لفوق لما شباك يبقى تحتها", () => p.Tucks, (x, v) => x.Tucks = v, "بتبقى خط رفيع عشان ما تغطيش تابات المتصفح، والضغط بيعدّي للي تحتها. عشان تفتحها، سيب الماوس لحظة على حافة الشاشة من فوق."),
                T("خلّيها رفيعة دايمًا وهي مقفولة", () => p.Slim, (x, v) => x.Slim = v, "حتى لو مفيش شباك تحتها.")),
            Section(u, "«يومي» بيعرض", null, [.. Enum.GetValues<HomeWidget>().Select(w => T(w.Name(), () => !p.HiddenWidgets.Contains(w), (x, v) => { if (v) x.HiddenWidgets.Remove(w); else x.HiddenWidgets.Add(w); }))]),
            Section(u, "الكيبورد", null, T("افتح جزيرة باختصار", () => p.Shortcut.IsEnabled, (x, v) => x.Shortcut = x.Shortcut with { IsEnabled = v }, "بيفتح «يومي» والمؤشر في خانة التاسك. Esc بيقفل."),
                Ui.H(14, Ui.V(1, u.Text("الاختصار"), u.If(() => m.ShortcutFailed, v => v.Text("برنامج تاني واخد الاختصار ده. جرّب غيره.", 11, 400, v.C.Bad))).Grow(), Recorder(u))),
            Section(u, "مواقيت الصلاة", null, Row(u, "المدينة", null, Menu(u, City.All, () => m.City, c => m.Set(x => x.CityId = c.Id), c => c.Name))),
            Section(u, "رمضان والتاريخ الهجري", null, T("وضع رمضان", () => p.Ramadan, (x, v) => x.Ramadan = v, "بيشتغل لوحده في رمضان: عدّاد للفطار والسحور، وأحاديث عن الصيام. وتنبيه الفطار والسحور ماشي مع تنبيه وقت الصلاة."),
                Row(u, "بداية الشهر", "الحساب بتقويم أم القرى. لو الرؤية عندك فرقت، عدّلها من هنا.", Choice(u, [-1, 0, 1], () => p.HijriShift, v => m.Set(x => x.HijriShift = v), v => v switch { -1 => "قبل بيوم", 0 => "زي الحساب", _ => "بعد بيوم" }))),
            Section(u, "التنبيهات", null, T("وقت الصلاة", () => p.PrayerAlerts, (x, v) => x.PrayerAlerts = v), T("أول ما وقت التاسك يبدأ", () => p.TaskAlerts, (x, v) => x.TaskAlerts = v), T("قبل مواعيد الكالندر بـ 10 دقايق", () => p.EventAlerts, (x, v) => x.EventAlerts = v),
                T("الشحن والبطارية الضعيفة", () => p.BatteryAlerts, (x, v) => x.BatteryAlerts = v), T("توصيل السماعات", () => p.HeadphoneAlerts, (x, v) => x.HeadphoneAlerts = v), T("وصول ملف جديد في التنزيلات", () => p.DownloadAlerts, (x, v) => x.DownloadAlerts = v, "بيتحط في صفحة الملفات أول ما ينزل.")),
            Section(u, "الحافظة", null, T("احفظ اللي بنسخه", () => p.KeepsClipboard, (x, v) => x.KeepsClipboard = v, "في الذاكرة بس، وبيتمسح لما تقفل التطبيق. كلمات السر مش بتتسجل."),
                T("نضّف اللينكات من التتبع", () => p.CleansLinks, (x, v) => x.CleansLinks = v, "بيشيل utm وfbclid وأمثالهم أول ما تنسخ اللينك.").With(e => u.Live(() => p.KeepsClipboard, on => { e.IsEnabled = on; e.Opacity = on ? 1 : 0.5; }))),
            Section(u, "", null, u.Toggle("افتح مع تشغيل ويندوز", () => launches, v => { LaunchesAtLogin = v; launches = LaunchesAtLogin; }), u.Pill("اقفل جزيرة", () => Application.Current.Shutdown())),
        ];
    }

    private static UIElement Recorder(Ui u)
    {
        var m = u.M;
        var waits = false;
        var b = u.Tap(u.Text(() => waits ? "اضغط الاختصار الجديد" : m.Prefs.Shortcut.Name, 12.5, 600).Ltr(), () => { });
        void Stop() { if (!waits) return; waits = false; m.ShortcutFailed = !m.SetShortcut(m.Prefs.Shortcut); m.Notify(); }
        b.Click += (_, _) =>
        {
            if (waits) { Stop(); return; }
            waits = true;
            // Else pressing the current one would open the island.
            m.SetShortcut(m.Prefs.Shortcut with { IsEnabled = false });
            b.Focusable = true;
            Keyboard.Focus(b);
            m.Notify();
        };
        b.PreviewKeyDown += (_, e) =>
        {
            if (!waits) return;
            e.Handled = true;
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.Escape) { Stop(); return; }
            if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            var mods = (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? Shortcut.Ctrl : 0) | (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) ? Shortcut.Alt : 0) | (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? Shortcut.Shift : 0)
                | (Native.IsDown(0x5B) || Native.IsDown(0x5C) ? Shortcut.Win : 0);
            // One that would take a key away from typing is no use.
            if ((mods & ~Shortcut.Shift) == 0 && k is < Key.F1 or > Key.F24) { System.Media.SystemSounds.Beep.Play(); return; }
            waits = false;
            var s = m.Prefs.Shortcut with { Key = (uint)KeyInterop.VirtualKeyFromKey(k), Modifiers = mods };
            if (s == m.Prefs.Shortcut) m.ShortcutFailed = !m.SetShortcut(s); else m.Set(p => p.Shortcut = s);
        };
        b.LostKeyboardFocus += (_, _) => Stop();
        u.Done(Stop);
        b.Height = 28; b.Padding = new(14, 0, 14, 0); b.Radius = new(8);
        b.SetFill(u.C.Raised);
        u.Live(() => m.Prefs.Shortcut.IsEnabled, on => { b.IsEnabled = on; });
        return b;
    }

    // Connections

    private static IEnumerable<UIElement?> Connections(Ui u)
    {
        var m = u.M;
        string address = "", message = "";
        var busy = false;
        TextBox? box = null;
        async void Add()
        {
            var link = address.Trim();
            if (link.Length == 0 || busy) return;
            busy = true; message = ""; m.Notify();
            var text = await CalendarService.Read(link);
            busy = false;
            if (text is null) message = "اللينك ده مش كالندر أو مش بيفتح. لازم يكون لينك iCal بيخلص بـ .ics.";
            else if (m.Prefs.Calendars.Exists(c => c.Address == link)) message = "الكالندر ده موجود.";
            else
            {
                var name = text.Split('\n').FirstOrDefault(l => l.StartsWith("X-WR-CALNAME:", StringComparison.OrdinalIgnoreCase))?[13..].Trim();
                m.Set(p => p.Calendars.Add(new() { Name = string.IsNullOrEmpty(name) ? "كالندر" : name, Address = link, Color = Colors12[(2 + p.Calendars.Count) % Colors12.Length] }));
                box!.Text = "";
                message = "اتربط.";
            }
            m.Notify();
        }
        var field = u.Field("https://…/basic.ics", _ => Add(), out box, changed: t => { address = t; m.Notify(); }, height: 30, ltr: true);

        var copied = "";
        UIElement Copy(Ui v, string name, string help, Func<string> text) => Row(v, name, help, v.Slot(() => copied == name, w => w.Pill(copied == name ? "اتنسخ" : "انسخ", () => { if (m.Clips.Write(text())) copied = name; }, size: 12)));
        string? claude = null;
        return
        [
            Section(u, "الكالندر", "من Google: إعدادات الكالندر بتاعك، وبعدين «Secret address in iCal format». من Outlook: Settings، Calendar، Shared calendars، وبعدين Publish وانسخ لينك الـ ICS. اللينك ده زي كلمة السر: أي حد معاه يقدر يقرا مواعيدك، فبيتحفظ على جهازك متشفّر.",
                u.Slot(() => string.Join('|', m.Prefs.Calendars.Select(c => $"{c.Id}{c.Name}{c.Color}{m.Calendar.Failed.Contains(c.Id)}")), v => m.Prefs.Calendars.Count == 0 ? v.Text("مفيش كالندر مربوط لسه", 12.5, 400, v.C.Ink2) : Ui.V(8, [.. m.Prefs.Calendars.Select(c =>
                    Ui.H(9, new Ellipse { Width = 10, Height = 10, Fill = Palette.Hex(c.Color) }, v.Text(c.Name).Grow(), m.Calendar.Failed.Contains(c.Id) ? v.Text("مش بيفتح دلوقتي", 11.5, 500, v.C.Bad) : null, Delete(v, c.Name, () => m.Set(p => p.Calendars.RemoveAll(x => x.Id == c.Id)))))])),
                Ui.V(6, Ui.H(8, field.Grow(), u.Slot(() => busy, v => v.Pill(busy ? "بيقرا…" : "اربط", Add, size: 12))), u.If(() => message.Length > 0, v => v.Text(() => message, 12, 400, () => v.C.Ink2).Wrap()))),
            Section(u, "الـAI", null, u.Toggle("اسمح لتطبيقات الـAI تستخدم جزيرة", () => m.Prefs.Mcp, v => m.Set(p => p.Mcp = v),
                    "زي Claude على الجهاز، عن طريق MCP. تقدر تقرا المواقيت والتاسكات والأوقات المشغولة من غير أسماء المواعيد، وتضيف تاسكات وتعلّم عليها، وتشغّل التركيز، وتطلّع تنبيه. ما تقدرش تمسح حاجة. اللي بتقراه بيوصل لشركة الـAI اللي بتستخدمه."),
                u.If(() => m.Prefs.Mcp, v => Ui.V(16,
                    Copy(v, "Claude Code", "انسخ الأمر وشغّله في الترمنال.", () => $"claude mcp add --scope user gezira -- \"{Environment.ProcessPath}\" --mcp"),
                    ClaudeFolders().Any() ? Ui.H(14, Ui.V(1, v.Text("\u200FClaude Desktop"), v.Text(() => claude ?? "بيضيف جزيرة لملف إعداد Claude، وبيسيب الباقي زي ما هو.", 11, 400, () => v.C.Ink2).Wrap()).Grow(), v.Pill("اربط", () => claude = ConnectClaude(), size: 12)) : null,
                    Copy(v, "تطبيق تاني بيدعم MCP", "انسخ الإعداد. لو ملف التطبيق فيه mcpServers، ضيف جزء gezira جواه.", () => Mcp.Settings(null, Environment.ProcessPath!))))),
        ];
    }

    /// <summary>Claude Desktop keeps its settings in one of two places, depending on how it was installed.</summary>
    private static IEnumerable<string> ClaudeFolders()
    {
        var packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
        var all = Directory.Exists(packages) ? Directory.EnumerateDirectories(packages, "Claude_*").Select(d => Path.Combine(d, "LocalCache", "Roaming", "Claude")) : [];
        return all.Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude")).Where(Directory.Exists);
    }

    /// <summary>What to tell the user.</summary>
    private static string ConnectClaude()
    {
        try
        {
            foreach (var folder in ClaudeFolders())
            {
                var file = Path.Combine(folder, "claude_desktop_config.json");
                var old = File.Exists(file) ? File.ReadAllText(file) : null;
                var changed = Mcp.Settings(old, Environment.ProcessPath!);
                if (old is not null) File.WriteAllText(Path.Combine(folder, "claude_desktop_config.before-gezira.json"), old);
                File.WriteAllText(file + ".new", changed);
                File.Move(file + ".new", file, true);
            }
            return "اتربط. اقفل Claude خالص من جنب الساعة وافتحه تاني.";
        }
        catch (McpFailure) { return "ملف إعداد Claude فيه خطأ ومش مقروء، فما غيّرتش فيه حاجة. صلّحه من Claude: الإعدادات، Developer، ثم Edit Config."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "ما قدرتش أكتب في ملف إعداد Claude."; }
    }

    // Clock

    private static IEnumerable<UIElement?> Clock(Ui u)
    {
        var m = u.M;
        UIElement Style(ClockStyle s)
        {
            var box = new Border { Height = 122, CornerRadius = new(16), BorderThickness = new(2.5), Background = Brushes.Black, Child = Pages.ClockFace(u, s).Center() };
            u.Live(() => m.Prefs.ClockStyle == s, on => box.BorderBrush = on ? Palette.Hex(AppModel.Blue) : Palette.Clear);
            var b = u.Tap(Ui.V(5, box, u.Text(s.Name(), 12.5).CenterX()), () => m.Set(p => p.ClockStyle = s)).Margin(4, 4, 4, 8);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(b, s.Name());
            return b;
        }
        return
        [
            Section(u, "اللون والخط", null, Row(u, "اللون", null, Swatches(u, () => m.Prefs.ClockColor, c => m.Set(p => p.ClockColor = c), true)), Row(u, "الخط", null, Choice(u, Enum.GetValues<ClockFont>(), () => m.Prefs.ClockFont, f => m.Set(p => p.ClockFont = f), f => f.Name()))),
            Section(u, "شكل الساعة", null, Ui.Cells(3, Enum.GetValues<ClockStyle>().Select(Style))),
        ];
    }

    // Worship

    private static IEnumerable<UIElement?> Worship(Ui u)
    {
        var m = u.M;
        var count = 10;
        void AddDhikr(TextBox b) { if (b.Text.Trim() is { Length: > 0 } t) { m.Edit(r => r.Adhkar.Add(new(t, count, true))); b.Text = ""; } }
        void AddExtra(TextBox b) { if (b.Text.Trim() is { Length: > 0 } t) { m.Edit(r => r.Extras.Add(new(Guid.NewGuid().ToString(), t))); b.Text = ""; } }
        var dhikr = u.Field("ذكر جديد", AddDhikr, out var one, height: 30);
        var extra = u.Field("مثلًا: قيام الليل", AddExtra, out var two, height: 30);
        return
        [
            Section(u, "الأذكار", null,
                u.Slot(() => string.Join('|', m.Records.Adhkar.Select(d => d.Id)), v => Ui.V(6, [.. m.Records.Adhkar.Select(d => Ui.H(8,
                    v.IconButton(() => d.IsEnabled ? "checkmark.circle.fill" : "circle", () => d.IsEnabled ? "شيلها من السبحة" : "ضيفها للسبحة", () => m.Edit(_ => d.IsEnabled = !d.IsEnabled), 15, 26, () => d.IsEnabled ? v.C.Good : v.C.Ink2),
                    v.Text(d.Text).Grow(), Count(v, () => d.Count, n => m.Edit(_ => d.Count = n), 1000, "مرة"), Delete(v, d.Text, () => m.Edit(r => r.Adhkar.Remove(d)))))])),
                Ui.H(10, dhikr.Grow(), Count(u, () => count, n => count = n, 1000, "مرة"), u.Pill("ضيف", () => AddDhikr(one), size: 12)),
                Ui.H(10, u.Text(() => $"السبحة بتمشي على اللي عليه علامة بالترتيب. النهارده: {m.Records.TasbeehLog.GetValueOrDefault(m.Today)} تسبيحة.", 11.5, 400, () => u.C.Ink2).Wrap().Grow(), u.Pill("رجّع الأذكار الأصلية", () => { m.Edit(r => r.Adhkar = Dhikr.Defaults()); m.RestartTasbeeh(); }, size: 11.5))),
            Section(u, "عبادات زيادة", null,
                u.Slot(() => string.Join('|', m.Records.Extras.Select(e => e.Id)), v => Ui.V(6, [.. m.Records.Extras.Select(e => Ui.H(8, v.Text(e.Name).Grow(), Delete(v, e.Name, () => m.Edit(r => r.Extras.Remove(e)))))])),
                Ui.H(10, extra.Grow(), u.Pill("ضيف", () => AddExtra(two), size: 12))),
        ];
    }

    // Habits and history

    private static UIElement Stat(Ui u, string title, Func<string> number, string symbol, uint color) => new Border
    {
        Background = Palette.Hex(color, 0.14), CornerRadius = new(12), Padding = new(12, 9, 12, 9), Margin = new(0, 0, 8, 0),
        Child = Ui.V(2, Ui.H(5, u.Icon(symbol, 11, Palette.Hex(color)), u.Text(title, 11, 500, Palette.Hex(color))).Start(), u.Text(() => number() is var s && s.EndsWith('%') ? $"\u200E{s}\u200E" : s, 19, 700).Start()),
    };

    /// <summary>Lines or bars over days, with a few dates under them.</summary>
    private sealed class DaysChart : FrameworkElement
    {
        public string[] Days = [];
        public List<(double[] Values, Brush Color)> Series = [];
        public bool Bars;
        public double Top = 1;
        public DaysChart(double height) { Height = height; FlowDirection = FlowDirection.LeftToRight; }
        protected override void OnRender(DrawingContext d)
        {
            double left = 34, w = ActualWidth - left - 4, h = ActualHeight - 20;
            if (w < 20 || Days.Length == 0) return;
            FormattedText T(string s) => new(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 10, Palette.Dark.Ink2, 1);
            for (var i = 0; i <= 2; i++)
            {
                var y = 4 + (h - 4) * (1 - i / 2.0);
                d.DrawRectangle(Palette.Hex(0xFFFFFF, 0.08), null, new(left, y, w, 1));
                var t = T(Bars ? (Top * i / 2).ToString("0.#") : $"{i * 50}%");
                d.DrawText(t, new(left - 6 - t.Width, y - t.Height / 2));
            }
            var cell = w / Days.Length;
            for (var i = 0; i < Days.Length; i += Math.Max(1, Days.Length / 6))
            {
                var t = T(DayKey.Date(Days[i]) is { } x ? $"{x.Day}/{x.Month}" : "");
                d.DrawText(t, new(Math.Min(left + cell * (i + 0.5) - t.Width / 2, ActualWidth - t.Width), h + 5));
            }
            if (!Bars) { foreach (var (v, c) in Series) WeekChart.DrawTrend(d, v, new(left + cell / 2, 4, w - cell, h - 4), Top, c, 2, 0); return; }
            for (var i = 0; i < Days.Length; i++)
            {
                var y = h;
                foreach (var (v, c) in Series)
                {
                    var tall = (h - 4) * v[i] / Top;
                    if (tall > 0) d.DrawRectangle(c, null, new(left + cell * i + cell * 0.15, y - tall, Math.Max(1, cell * 0.7), tall));
                    y -= tall;
                }
            }
        }
    }

    private static FrameworkElement Legend(Ui u, IEnumerable<(string Name, uint Color)> items)
    {
        var w = new WrapPanel();
        foreach (var (n, c) in items) w.Children.Add(Ui.H(5, new Ellipse { Width = 8, Height = 8, Fill = Palette.Hex(c) }, u.Text(n, 11.5)).Margin(0, 0, 14, 4));
        return w;
    }

    private static readonly string[] HabitSymbols = ["star.fill", "drop.fill", "figure.run", "book.fill", "bed.double.fill", "fork.knife", "pills.fill", "brain.head.profile", "pencil", "leaf.fill", "dumbbell.fill", "phone.down.fill", "banknote.fill", "heart.fill"];

    private static IEnumerable<UIElement?> Habits(Ui u)
    {
        var m = u.M;
        var r = m.Records;
        string symbol = HabitSymbols[0];
        uint color = Colors12[2];
        var target = 1;
        void Add(TextBox b) { if (b.Text.Trim() is { Length: > 0 } t) { m.Edit(x => x.Habits.Add(new(t, symbol, color, target))); b.Text = ""; target = 1; } }
        var field = u.Field("مثلًا: مشي نص ساعة", Add, out var box, height: 30);
        double Average() { var days = DayKey.Last(30, m.Now); return r.Habits.Count == 0 ? 0 : days.Average(d => r.Habits.Average(h => r.HabitProgress(h, d))); }
        UIElement Pick(string s)
        {
            var b = u.Tap(u.Icon(s, 14, u.C.Ink), () => symbol = s, s).Size(28, 28);
            b.ToolTip = null;
            b.Radius = new(7);
            u.Live(() => symbol == s, on => b.SetFill(on ? Palette.Hex(AppModel.Blue, 0.45) : Palette.Clear));
            return b;
        }
        return
        [
            Section(u, "", null,
                Ui.Cells(3, Stat(u, "النهارده", () => $"\u200E{r.Habits.Count(h => r.HabitProgress(h, m.Today) >= 1)}/{r.Habits.Count}\u200E", "checkmark.circle.fill", AppModel.Good), Stat(u, "أطول سلسلة شغالة", () => ArabicText.Days(r.Habits.Count == 0 ? 0 : r.Habits.Max(h => r.HabitStreak(h, m.Now))), "flame.fill", 0xF2A33A), Stat(u, "آخر 30 يوم", () => $"{(int)Math.Round(Average() * 100)}%", "chart.line.uptrend.xyaxis", 0x6FA8FF)),
                Row(u, "شكل الجرافات", null, Choice(u, Enum.GetValues<ChartStyle>(), () => m.Prefs.ChartStyle, v => m.Set(p => p.ChartStyle = v), v => v.Name()))),
            Section(u, "آخر 30 يوم", null, u.Slot(() => m.Today + string.Join('|', r.Habits.Select(h => $"{h.Id}{h.Color}{h.Target}{r.HabitCount(h, m.Today)}")), v =>
            {
                if (r.Habits.Count == 0) return v.Text("ضيف عادة تحت وهيظهر تقدّمك هنا.", 12.5, 400, v.C.Ink2);
                var days = DayKey.Last(30, m.Now);
                return Ui.V(8, new DaysChart(170) { Days = days, Series = [.. r.Habits.Select(h => (days.Select(d => r.HabitProgress(h, d)).ToArray(), Palette.Hex(h.Color)))] }, Legend(v, r.Habits.Select(h => (h.Name, h.Color))));
            })),
            u.If(() => r.Habits.Count > 0, w => Section(w, "عاداتك", null, w.Slot(() => string.Join('|', r.Habits.Select(h => h.Id)), v => Ui.V(9, [.. r.Habits.Select(h => Ui.H(10,
                new Border { Width = 28, Height = 28, CornerRadius = new(7), Background = Palette.Hex(h.Color, 0.35), Child = v.Icon(h.Symbol, 13, Brushes.White).Center() },
                Ui.V(-1, v.Text(h.Name), v.Text(() => r.HabitStreak(h, m.Now) is > 0 and var s ? ArabicText.Days(s) + " ورا بعض" : "لسه مبدأتش سلسلة", 11, 400, () => v.C.Ink2)).Grow(),
                Count(v, () => h.Target, n => m.Edit(_ => h.Target = n), 50, "مرة في اليوم"), Delete(v, h.Name, () => m.Edit(x => x.Habits.Remove(h)))))])))),
            Section(u, "عادة جديدة", null, field, Row(u, "الأيقونة", null, Ui.H(2, [.. HabitSymbols.Select(Pick)])), Row(u, "اللون", null, Swatches(u, () => color, c => color = c)), Row(u, "الهدف", null, Count(u, () => target, n => target = n, 50, "مرة في اليوم")), u.Pill("ضيف العادة", () => Add(box))),
        ];
    }

    private static IEnumerable<UIElement?> History(Ui u)
    {
        var m = u.M;
        var r = m.Records;
        const uint first = AppModel.Good, second = 0x4FC3D9;
        int kind = 0, period = 0;
        string[] Days()
        {
            if (period < 3) return DayKey.Last(period switch { 0 => 7, 1 => 30, _ => 90 }, m.Now);
            var from = r.FirstDay is { } d ? DayKey.Date(d) : null;
            return DayKey.Last(from is { } f ? Math.Clamp((int)(m.Now.LocalDateTime - f).TotalDays + 2, 7, 3650) : 7, m.Now);
        }
        UIElement Tiles(Ui v, string[] days) => Ui.Cells(3, kind switch
        {
            0 => [Stat(v, "من الصلوات اتعلّم عليها", () => $"{days.Sum(r.PrayersDone) * 100 / (days.Length * 5)}%", "checkmark.seal.fill", first), Stat(v, "ورا بعض بالخمس صلوات", () => ArabicText.Days(r.PrayerStreak(m.Now)), "flame.fill", 0xF2A33A), Stat(v, "عبادة زيادة خلصتها", () => days.Sum(r.ExtrasDone).ToString(), "sparkles", second)],
            1 => [Stat(v, "خلصت", () => r.Tasks.Count(t => t.IsDone && days.Contains(t.Day)).ToString(), "checkmark.circle.fill", first), Stat(v, "من اللي كتبته", () => { var all = r.Tasks.Where(t => days.Contains(t.Day)).ToList(); return all.Count == 0 ? "0%" : $"{all.Count(t => t.IsDone) * 100 / all.Count}%"; }, "percent", 0x6FA8FF)],
            _ => (UIElement[])[Stat(v, "وقت التركيز", () => ArabicText.Duration(days.Sum(d => r.FocusLog.GetValueOrDefault(d)?.Minutes ?? 0)), "timer", first), Stat(v, "جلسات", () => days.Sum(d => r.FocusLog.GetValueOrDefault(d)?.Sessions ?? 0).ToString(), "number", 0x6FA8FF), Stat(v, "أيام وصلت للهدف", () => days.Count(d => r.FocusLog.GetValueOrDefault(d)?.Minutes >= m.Prefs.Focus.DailyGoal).ToString(), "target", 0xF2A33A)],
        });
        UIElement Line(Ui v, string d) => Ui.H(10, [v.Text(ArabicText.DayMonth(DayKey.Date(d)!.Value), 12.5).Grow(), .. kind switch
        {
            0 => [.. PrayerInfo.Obligatory.Select(p => (UIElement)Ui.V(1, v.Icon(r.IsDone(p.RecordId(), d) ? "checkmark.circle.fill" : "circle", 13, r.IsDone(p.RecordId(), d) ? Palette.Hex(first) : v.C.Ink2), v.Text(p.Name(), 10, 400, v.C.Ink2).CenterX()).Size(42)), v.Text($"+{r.ExtrasDone(d)}", 12, 600, Palette.Hex(second)).Ltr().Size(30)],
            1 => [v.Text($"{r.Tasks.Count(t => t.Day == d && t.IsDone)}/{r.Tasks.Count(t => t.Day == d)}", 12.5, 500, v.C.Ink2).Ltr()],
            _ => (UIElement[])[v.Text($"{r.FocusLog.GetValueOrDefault(d)?.Minutes ?? 0} د · {r.FocusLog.GetValueOrDefault(d)?.Sessions ?? 0} جلسة", 12.5, 500, v.C.Ink2)],
        }]);
        return
        [
            Ui.H(12, Choice(u, [0, 1, 2], () => kind, k => kind = k, k => k switch { 0 => "الصلوات والعبادات", 1 => "التاسكس", _ => "التركيز" }), Ui.Spacer(), Choice(u, [0, 1, 2, 3], () => period, k => period = k, k => k switch { 0 => "أسبوع", 1 => "شهر", 2 => "3 شهور", _ => "من البداية" })),
            u.Slot(() => (kind, period, m.Today), v =>
            {
                var days = Days();
                List<(double[], Brush)> series = kind switch
                {
                    0 => [([.. days.Select(d => (double)r.PrayersDone(d))], Palette.Hex(first)), ([.. days.Select(d => (double)r.ExtrasDone(d))], Palette.Hex(second))],
                    1 => [([.. days.Select(d => (double)r.Tasks.Count(t => t.Day == d && t.IsDone))], Palette.Hex(first))],
                    _ => [([.. days.Select(d => (double)(r.FocusLog.GetValueOrDefault(d)?.Minutes ?? 0))], Palette.Hex(first))],
                };
                var top = Math.Max(2, Enumerable.Range(0, days.Length).Max(i => series.Sum(s => s.Item1[i])));
                return Ui.V(20, Section(v, "", null, Tiles(v, days), Ui.V(8, new DaysChart(190) { Bars = true, Days = days, Series = series, Top = top }, kind == 0 ? Legend(v, [("الصلوات", first), ("عبادات زيادة", second)]) : null)),
                    Section(v, "يوم بيوم", null, [.. days.Reverse().Take(60).Select(d => Line(v, d))]));
            }),
        ];
    }

    // The companion

    private static IEnumerable<UIElement?> Friend(Ui u)
    {
        var m = u.M;
        var c = m.Prefs.Companion;
        UIElement Pick(string s)
        {
            return u.Slot(() => (c.Symbol == s, c.Color), v =>
            {
                var on = c.Symbol == s;
                var b = v.Tap(v.Icon(s, 15, on ? Brushes.Black : Palette.Hex(c.Color)), () => m.Set(p => p.Companion.Symbol = s)).Size(38, 38).Margin(0, 0, 0, 6);
                AutomationProperties.SetName(b, s);
                b.Radius = new(9);
                b.SetFill(on ? Palette.Hex(c.Color) : v.C.Raised);
                return b;
            });
        }
        return
        [
            Section(u, "", null, u.Toggle("شغّال", () => c.IsEnabled, v => m.Set(p => p.Companion.IsEnabled = v), "بيطلع كل شوية بذكر أو تذكير، وبيقولك صباح الخير."),
                Ui.H(10, u.Slot(() => (c.Symbol, c.Color, c.Motion), v => new Border { Height = 34, CornerRadius = new(17), Background = Brushes.Black, Padding = new(16, 0, 16, 0), Child = Ui.H(8, Pages.Moving(v, c.Symbol, c.Motion, Palette.Hex(c.Color), 14), v.Text("صلِّ على النبي ﷺ", 13, 600)) }), Ui.Spacer(), u.Pill("جرّب دلوقتي", m.ShowCompanion, size: 12))),
            Section(u, "الأيقونة", null, Ui.Cells(8, Companion.Symbols.Select(Pick))),
            Section(u, "اللون والحركة", null, Row(u, "اللون", null, Swatches(u, () => c.Color, v => m.Set(p => p.Companion.Color = v))), Row(u, "الحركة", null, Choice(u, Enum.GetValues<Motion>(), () => c.Motion, v => m.Set(p => p.Companion.Motion = v), v => v.Name())),
                Row(u, "بيطلع كل", null, Menu(u, [5, 10, 15, 30, 45, 60, 120], () => c.Minutes, v => m.Set(p => p.Companion.Minutes = v), v => $"{v} دقيقة"))),
        ];
    }

    // YouTube

    private static IEnumerable<UIElement?> Channels(Ui u)
    {
        var m = u.M;
        string message = "";
        var busy = false;
        TextBox? link = null, topic = null;
        async void Add()
        {
            if (busy || link!.Text.Trim().Length == 0) return;
            busy = true; message = ""; m.Notify();
            var found = await YouTubeService.Resolve(link.Text, topic!.Text.Trim() is { Length: > 0 } t ? t : "تاني");
            busy = false;
            if (found is null) message = "ملقتش القناة. اتأكد من اللينك أو اكتبها @الاسم.";
            else if (m.Prefs.Channels.Exists(c => c.Id == found.Id)) message = "القناة دي موجودة.";
            else { m.Set(p => p.Channels.Add(found)); link.Text = ""; message = "اتضافت " + found.Name; }
            m.Notify();
        }
        var a = u.Field("لينك القناة أو اسمها، زي @channel", _ => Add(), out link, height: 30);
        var b = u.Field("القسم، مثلًا: قرآن", _ => Add(), out topic, height: 30);
        return
        [
            Section(u, "القنوات", "أحدث فيديوهات القنوات دي بتظهر في صفحة يوتيوب. مش محتاج حساب ولا مفتاح.", u.Slot(() => string.Join('|', m.Prefs.Channels.Select(c => c.Id)), v => Ui.V(7, [.. m.Prefs.Channels.Select(c =>
                Ui.H(10, v.Text(c.Name).Grow(), v.Field("القسم", _ => Keyboard.ClearFocus(), out _, c.Topic, t => { if (t.Trim().Length > 0) m.Set(_ => c.Topic = t.Trim()); }).Size(130, 26), Delete(v, c.Name, () => m.Set(p => p.Channels.Remove(c)))))]))),
            Section(u, "قناة جديدة", null, a, b, Ui.H(10, u.Slot(() => busy, v => v.Pill(busy ? "بيدوّر…" : "ضيف القناة", Add)), u.Text(() => message, 12, 400, () => u.C.Ink2).Grow())),
        ];
    }
}
