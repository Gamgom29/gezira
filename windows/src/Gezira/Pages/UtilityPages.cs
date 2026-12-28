using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Automation;
using System.Windows.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Gezira;

public static partial class Pages
{
    // Camera

    public static UIElement CameraPage(Ui u)
    {
        var m = u.M;
        var c = m.Camera;
        const double h = 300, w = h * 1.6;
        var picture = new Image { Stretch = Stretch.UniformToFill, RenderTransformOrigin = new(0.5, 0.5), FlowDirection = FlowDirection.LeftToRight };
        u.Live(() => c.Picture, p => picture.Source = p);
        u.Live(() => c.IsMirrored, on => picture.RenderTransform = new ScaleTransform(on ? -1 : 1, 1));
        var view = new Border
        {
            Width = w, Height = h, Background = u.C.Card, Clip = new RectangleGeometry(new(0, 0, w, h), 20, 20),
            Child = Ui.Z(picture, u.Slot(() => c.State, v => c.State switch
            {
                CameraState.Running => null,
                CameraState.Missing => v.Text("مش لاقي كاميرا شغالة", 13, 500, v.C.Ink2).Center(),
                CameraState.Denied => Ui.V(9, v.Text("اسمح للتطبيقات تستخدم الكاميرا", 13, 500, v.C.Ink2), v.Pill("افتح الإعدادات", () => Web.Open("ms-settings:privacy-webcam")).CenterX()).Center(),
                _ => v.Text("بتفتح الكاميرا…", 13, 500, v.C.Ink2).Center(),
            }), u.If(() => c.Flash, _ => new Border { Background = Brushes.White })),
        };
        var shoot = u.Tap(new Border { Width = 54, Height = 54, CornerRadius = new(27), BorderBrush = u.C.Ink, BorderThickness = new(2.5), Padding = new(3), Child = new Border { CornerRadius = new(22), Background = u.C.Ink } }, c.TakePhoto, "صوّر");
        var side = Ui.V(12, shoot.CenterX(),
            u.IconButton(() => "arrow.left.and.right", () => c.IsMirrored ? "اعرضها زي ما الناس شايفاك" : "اعرضها زي المراية", () => c.IsMirrored = !c.IsMirrored, 14, 34, () => c.IsMirrored ? u.Sky : u.C.Ink).CenterX(),
            u.If(() => c.Cameras.Count > 1, v => v.IconButton("arrow.triangle.2.circlepath.camera", "الكاميرا التانية", c.Next, 14, 34)).CenterX(),
            u.Text("الصور بتتحفظ في \u200EPictures\\Gezira\u200E وبتظهر في الملفات", 10, 400, u.C.Ink2).Wrap(TextAlignment.Center)).Size(100);
        u.Live(() => c.State == CameraState.Running, on => { side.IsEnabled = on; side.Opacity = on ? 1 : 0.5; });
        return Ui.H(16, view, side).Center();
    }

    // Files and what was copied share one word at the top

    public static UIElement FilesPage(Ui u)
    {
        var m = u.M;
        return Ui.V(12, u.Segments([Tab.Files, Tab.Clipboard], () => m.Tab, t => m.Tab = t, t => t == Tab.Files ? "الملفات" : "اللي نسخته"), (m.Tab == Tab.Files ? Files(u) : Clipboard(u)).Grow());
    }

    private static FrameworkElement Files(Ui u)
    {
        var m = u.M;
        var blue = u.C.Of(0x6FA8FF, 0x1B5FC4);
        var share = u.Tap(Ui.V(5, u.Icon("square.and.arrow.up", 22, blue).CenterX(), u.Text("شارك", 14, 700, blue).CenterX(), u.Text("ابعت الملفات بمشاركة ويندوز لجهاز قريب أو تطبيق تاني", 11, 400, u.C.Ink2).Wrap(TextAlignment.Center)), () => Share(m), "شارك الملفات").Size(170);
        share.Radius = new(18);
        share.Padding = new(12, 0, 12, 0);
        share.SetFill(Palette.Hex(0x3E8BFF, 0.16));
        var box = new System.Windows.Shapes.Rectangle { RadiusX = 18, RadiusY = 18, StrokeThickness = 1.5, StrokeDashArray = [5, 4], IsHitTestVisible = false };
        u.Live(() => m.IsDropTargeted ? u.Sky : u.C.Track, b => box.Stroke = b);
        u.Live(() => m.IsDropTargeted || m.Prefs.Files.Count == 0, on => box.Visibility = on ? Visibility.Visible : Visibility.Hidden);
        return Ui.H(22, share.Tall(), Ui.Z(box, u.Slot(() => (string.Join('|', m.Prefs.Files), m.IsDropTargeted), v => m.Prefs.Files.Count == 0
            ? Ui.H(8, v.Icon("tray.and.arrow.down.fill", 15, m.IsDropTargeted ? v.Sky : v.C.Ink2), v.Text(m.IsDropTargeted ? "سيبها هنا" : "اسحب ملفاتك هنا وخدها وقت ما تحتاجها", 13, 500, m.IsDropTargeted ? v.Sky : v.C.Ink2)).Center()
            : Ui.V(6, Ui.Scroll(Ui.H(4, [.. m.Prefs.Files.Select(f => FileTile(v, f))]), horizontal: true).Grow(), v.Pill("فضّي الكل", m.ClearFiles, size: 11.5)).Margin(10, 6, 10, 6))).Tall().Grow());
    }

    private static UIElement FileTile(Ui u, string path)
    {
        var picture = new Image { Width = 56, Height = 56, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        Load();
        var name = u.Text(Path.GetFileName(path), 11);
        name.TextAlignment = TextAlignment.Center;
        var x = u.IconButton("xmark.circle.fill", "شيل من القائمة", () => u.M.RemoveFile(path), 14, 22).Start().Top();
        x.Visibility = Visibility.Collapsed;
        var t = new Border { Width = 96, Height = 96, CornerRadius = new(10), Background = Palette.Clear, Padding = new(5), Child = Ui.Z(Ui.V(5, picture, name).Center(), x), ToolTip = path };
        AutomationProperties.SetName(t, Path.GetFileName(path));
        t.MouseEnter += (_, _) => { t.Background = u.C.Raised; x.Visibility = Visibility.Visible; };
        t.MouseLeave += (_, _) => { t.Background = Palette.Clear; x.Visibility = Visibility.Collapsed; };
        Point? from = null;
        t.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { from = null; Web.Open(path); } else from = e.GetPosition(t); };
        t.MouseLeftButtonUp += (_, _) => from = null;
        t.MouseMove += (_, e) =>
        {
            if (from is not { } p || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(t) - p).Length < 6) return;
            from = null;
            var data = new System.Windows.DataObject(DataFormats.FileDrop, new[] { path });
            data.SetData(OwnFile, true);
            DragDrop.DoDragDrop(t, data, DragDropEffects.Copy | DragDropEffects.Link);
        };
        return t;

        async void Load()
        {
            picture.Source = null;
            try
            {
                IStorageItem item = Directory.Exists(path) ? await StorageFolder.GetFolderFromPathAsync(path) : await StorageFile.GetFileFromPathAsync(path);
                using var s = item is StorageFile f ? await f.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 112) : await ((StorageFolder)item).GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 112);
                if (s is null) return;
                using var memory = new MemoryStream();
                await s.AsStreamForRead().CopyToAsync(memory);
                picture.Source = Web.Image(memory.ToArray());
            }
            // A picture is only decoration: the name is still there.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or ArgumentException) { }
        }
    }

    /// <summary>The share window of Windows, with every file on the shelf.</summary>
    private static async void Share(AppModel m)
    {
        if (m.Prefs.Files.Count == 0 || Application.Current.Windows.OfType<IslandWindow>().FirstOrDefault() is not { } island) return;
        try
        {
            var items = new List<IStorageItem>();
            foreach (var f in m.Prefs.Files) items.Add(Directory.Exists(f) ? await StorageFolder.GetFolderFromPathAsync(f) : await StorageFile.GetFileFromPathAsync(f));
            var h = new System.Windows.Interop.WindowInteropHelper(island).Handle;
            var share = DataTransferManagerInterop.GetForWindow(h);
            void Fill(DataTransferManager s, DataRequestedEventArgs e)
            {
                share.DataRequested -= Fill;
                e.Request.Data.Properties.Title = items.Count == 1 ? items[0].Name : $"{items.Count} ملفات";
                e.Request.Data.SetStorageItems(items);
            }
            share.DataRequested += Fill;
            island.TakeKeyboard();
            DataTransferManagerInterop.ShowShareUIForWindow(h);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Log.Write(e.ToString());
            m.Show(new("exclamationmark.triangle.fill", "مشاركة ويندوز ما فتحتش") { Sound = false, Color = AppModel.Bad }, 4);
        }
    }

    private static FrameworkElement Clipboard(Ui u)
    {
        var m = u.M;
        Guid? copied = null;
        UIElement Note(Ui v, ClipboardService.Item i)
        {
            var bar = new Border { Height = 2.5, CornerRadius = new(1.25) };
            var isColor = i.Text.Length == 7 && i.Text[0] == '#' && uint.TryParse(i.Text.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out _);
            v.Live(() => copied == i.Id ? v.C.Good : isColor ? Palette.Hex(Convert.ToUInt32(i.Text[1..], 16)) : v.Sky, b => bar.Background = b);
            var text = v.Text(i.Text.Length > 300 ? i.Text[..300] : i.Text).Wrap();
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.VerticalAlignment = VerticalAlignment.Top;
            if (!i.Text.Any(c => c is >= '\u0600' and <= '\u06FF')) text.FlowDirection = FlowDirection.LeftToRight;
            var body = v.Tap(Ui.V(8, bar, text.Grow(), v.Text(() => copied == i.Id ? "اتنسخ" : " ", 11.5, 600, () => v.C.Good)), () => { m.Clips.Copy(i); copied = i.Id; });
            body.HorizontalContentAlignment = HorizontalAlignment.Stretch; body.VerticalContentAlignment = VerticalAlignment.Stretch;
            AutomationProperties.SetName(body, i.Text);
            return Ui.Z(body, v.IconButton("xmark", "امسح", () => m.Clips.Remove(i), 9, 22, v.C.Ink2).End().Bottom()).Size(200).Tall();
        }
        return u.Slot(() => (m.Prefs.KeepsClipboard, string.Join('|', m.Clips.Items.Select(i => i.Id))), v =>
        {
            if (!m.Prefs.KeepsClipboard) return Ui.V(8, v.Text("حفظ اللي بتنسخه مقفول", 13, 400, v.C.Ink2), v.Pill("شغّله", () => m.Set(p => p.KeepsClipboard = true), size: 12).CenterX()).Center();
            if (m.Clips.Items.Count == 0) return v.Text("انسخ أي نص وهتلاقيه هنا. كلمات السر مش بتتسجل.", 13, 400, v.C.Ink2).Center();
            return Ui.V(8, Ui.Scroll(Ui.H(22, [.. m.Clips.Items.Select(i => Note(v, i))]), horizontal: true).Grow(),
                Ui.H(0, v.Pill("امسح الكل", m.Clips.Items.Clear, size: 11.5), Ui.Spacer(), v.Text("اضغط على أي حاجة تنسخها تاني", 11.5, 500, v.C.Ink2)));
        });
    }

    // The shortcuts and the computer's own numbers share one word at the top

    public static UIElement ToolsPage(Ui u)
    {
        var m = u.M;
        return Ui.V(12, u.Segments([Tab.Tools, Tab.Monitor], () => m.Tab, t => m.Tab = t, t => t == Tab.Tools ? "اختصارات" : "الجهاز"), (m.Tab == Tab.Tools ? Tools(u) : Monitor(u)).Grow());
    }

    private sealed class Trend : FrameworkElement
    {
        public double[] Values = [];
        public Brush Color = Brushes.White;
        public Trend() => FlowDirection = FlowDirection.LeftToRight;
        protected override void OnRender(DrawingContext d) => WeekChart.DrawTrend(d, Values, new(0, 2, ActualWidth, Math.Max(1, ActualHeight - 4)), 1, Color, 1.5);
    }

    private static string Gigabytes(double b) => $"{b / (1L << 30):0.0} ج.ب";
    private static string Rate(double v) => v >= 1e6 ? $"{v / 1e6:0.0} م.ب/ث" : $"{(v >= 1000 ? v / 1000 : 0):0} ك.ب/ث";

    private static FrameworkElement Monitor(Ui u)
    {
        var x = u.M.Monitor;
        double Peak() => Math.Max(100_000, x.Samples.Count == 0 ? 0 : x.Samples.Max(s => Math.Max(s.Down, s.Up)));
        UIElement Metric(string name, string symbol, Func<string> value, Func<string> note, Func<MonitorService.Sample, double> of, Brush color)
        {
            var t = new Trend { Color = color };
            u.Live(() => (x.Samples.Count, x.Last), _ => { t.Values = [.. x.Samples.Select(of)]; t.InvalidateVisual(); });
            return Ui.V(3, u.CardTitle(name, symbol), u.Text(value, 25, 700, () => color).Start(), u.Text(note, 11, 400, () => u.C.Ink2).Start(), t.Grow()).Tall().Grow();
        }
        return Ui.H(26,
            Metric("المعالج", "cpu", () => Isolate(Percent(x.Last.Cpu)), () => " ", s => s.Cpu, u.C.Of(0xFFB04D, 0x9A5700)),
            Metric("الجرافيك", "square.3.layers.3d", () => Isolate(Percent(x.Last.Gpu)), () => " ", s => s.Gpu, u.C.Of(0xFF7D92, 0xC2304F)),
            Metric("الرامات", "memorychip", () => Gigabytes(x.MemoryUsed), () => "من " + Gigabytes(x.MemoryTotal), s => s.Memory, u.C.Of(0x6FA8FF, 0x1B5FC4)),
            Metric("النت", "network", () => "↓ " + Rate(x.Last.Down), () => "↑ " + Rate(x.Last.Up), s => s.Down / Peak(), u.C.Good),
            Ui.V(8, u.CardTitle("الجهاز", "laptopcomputer"),
                u.Text(() => $"فاضي {Gigabytes(x.DiskFree)} من {Gigabytes(x.DiskTotal)}", 12, 600).Start(), Bar(u, () => 1 - (double)x.DiskFree / Math.Max(1, x.DiskTotal), () => u.C.Ink2).Size(double.NaN, 5),
                u.If(() => x.BatteryHealth is not null, v => v.Text(() => $"صحة البطارية {Isolate(x.BatteryHealth + "%")}", 11.5)),
                u.Text(() => "شغال من " + MonitorService.Uptime, 11.5, 400, () => u.C.Ink2).Start()).Tall().Grow());
    }

    private static FrameworkElement Tools(Ui u)
    {
        var m = u.M;
        UIElement Action(QuickAction a) => u.Slot(() => (a.Symbol(), a.IsOn(), u.Sky), v =>
        {
            var on = a.IsOn();
            var disc = new Border { Width = 40, Height = 40, CornerRadius = new(20), Background = on ? v.Sky : v.C.Raised, Child = v.Icon(a.Symbol(), 16, on ? v.C.OnAccent : v.C.Ink).Center() };
            var b = v.Tap(Ui.V(5, disc.CenterX(), v.Text(a.Name, 11.5).CenterX()), a.Run);
            AutomationProperties.SetName(b, a.Name);
            AutomationProperties.SetItemStatus(b, on ? "شغال" : "");
            return b.Margin(0, 0, 0, 12);
        });
        return Ui.H(24, Ui.Cells(5, QuickAction.All(m).Select(Action)).Top().Grow(), u.Rule(), Awake(u).Size(200).Top(), u.Rule(), TasbeehCounter(u).Size(200).Top());
    }

    private static FrameworkElement Awake(Ui u)
    {
        var k = u.M.KeepAwake;
        return Ui.V(10, u.CardTitle("منع النوم", "cup.and.saucer.fill"),
            u.Slot(() => (k.IsOn, u.Sky), v =>
            {
                var b = v.Tap(v.Icon(k.IsOn ? "eye.fill" : "moon.zzz.fill", 18, k.IsOn ? v.C.OnAccent : v.C.Ink), () => { if (k.IsOn) k.Stop(); else k.Start(null); }, k.IsOn ? "سيب الجهاز ينام" : "امنع النوم").Size(46, 46);
                b.Radius = new(23);
                b.SetFill(k.IsOn ? v.Sky : v.C.Raised);
                return b;
            }).CenterX(),
            u.Text(() => k.Until is { } t ? "صاحي لحد " + ArabicText.Clock(AppModel.Minute(t)) : k.IsOn ? "صاحي على طول" : "الجهاز هينام عادي", 11, 400, () => u.C.Ink2).CenterX(),
            Ui.H(4, [.. new[] { 30, 60, 120 }.Select(n => u.Pill(ArabicText.Duration(n), () => k.Start(n), size: 11.5, pad: 9))]).CenterX());
    }

    private static FrameworkElement TasbeehCounter(Ui u)
    {
        var m = u.M;
        return u.Slot(() => (m.Dhikr?.Id, m.Adhkar.Count), v =>
        {
            var title = v.CardTitle("السبحة", "circle.hexagongrid.fill");
            if (m.Dhikr is not { } d) return Ui.V(20, title, v.Pill("اختار أذكارك", () => m.OpenSettings(SettingsPage.Worship), size: 12).CenterX());
            var ring = v.Tap(Ui.Z(v.Ring(() => (double)m.TasbeehCount / Math.Max(1, d.Count), () => v.Sky, 4), v.Text(() => m.TasbeehCount.ToString(), 19, 700).Center()), m.Tasbeeh).Size(74, 74);
            ring.HorizontalContentAlignment = HorizontalAlignment.Stretch; ring.VerticalContentAlignment = VerticalAlignment.Stretch;
            AutomationProperties.SetName(ring, d.Text);
            v.Live(() => m.TasbeehCount, n => AutomationProperties.SetItemStatus(ring, $"{n} من {d.Count}"));
            return Ui.V(8, Ui.H(0, title, Ui.Spacer(), v.Text(Isolate($"{m.TasbeehIndex % m.Adhkar.Count + 1}/{m.Adhkar.Count}"), 11.5, 400, v.C.Ink2)), ring.CenterX(), v.Text(d.Text, 12, 700).CenterX(),
                Ui.H(4, v.Pill("اللي بعده", m.NextDhikr, size: 11, pad: 9), v.Pill("من الأول", m.RestartTasbeeh, size: 11, pad: 9)).CenterX());
        });
    }
}
