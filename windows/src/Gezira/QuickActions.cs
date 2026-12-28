using System.Drawing.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Bitmap = System.Drawing.Bitmap;

namespace Gezira;

/// <summary>One-tap system actions. Each runs only when the user presses it.</summary>
public sealed record QuickAction(string Name, Func<string> Symbol, Func<bool> IsOn, Action Run)
{
    public static QuickAction[] All(AppModel m)
    {
        QuickAction A(string name, string symbol, Action run, Func<bool>? on = null) => new(name, () => symbol, on ?? (() => false), run);
        return
        [
            A("منع النوم", "cup.and.saucer.fill", () => { if (m.KeepAwake.IsOn) m.KeepAwake.Stop(); else m.KeepAwake.Start(null); }, () => m.KeepAwake.IsOn),
            A("ابدأ تركيز", "timer", m.TogglePomodoro, () => m.Pomodoro.Countdown.IsRunning),
            A("غامق/فاتح", "circle.lefthalf.filled", ToggleDark),
            new("المايك", () => m.IsMicMuted ? "mic.slash.fill" : "mic.fill", () => m.IsMicMuted, m.ToggleMic),
            A("لون", "eyedropper", () => PickColor(m)),
            A("نص من الشاشة", "text.viewfinder", () => ReadText(m)),
            A("خبّي الديسكتوب", "menubar.dock.rectangle", ToggleDesktop, () => iconsHidden ??= AreIconsHidden),
            A("سكرين شوت", "camera.viewfinder", () => { m.RequestClose(); After(() => Web.Open("ms-screenclip:")); }),
            // Win + Shift + R starts a recording in the Snipping Tool.
            A("تسجيل الشاشة", "record.circle", () => { m.RequestClose(); After(() => Native.Press(0x5B, 0x10, 0x52)); }),
            A("اقفل الشاشة", "lock.fill", () => Native.LockWorkStation()),
        ];
    }

    /// <summary>Once the island is out of the picture.</summary>
    private static async void After(Action a) { await Task.Delay(450); a(); }

    private const string Themes = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    private static void ToggleDark()
    {
        using var k = Registry.CurrentUser.CreateSubKey(Themes);
        var light = k.GetValue("AppsUseLightTheme") is int and 0 ? 1 : 0;
        k.SetValue("AppsUseLightTheme", light);
        k.SetValue("SystemUsesLightTheme", light);
        // Programs that hang must not hold this one.
        Task.Run(() => Native.SendMessageTimeout(0xFFFF, 0x1A, 0, "ImmersiveColorSet", 2, 300, out _));
    }

    private static bool? iconsHidden;
    private static bool AreIconsHidden { get { using var k = Registry.CurrentUser.OpenSubKey(Explorer); return k?.GetValue("HideIcons") is int and 1; } }
    private static void ToggleDesktop()
    {
        // The same command as "Show desktop icons" in the desktop's own menu.
        var view = Native.FindWindowEx(Native.FindWindow("Progman", null), 0, "SHELLDLL_DefView", null);
        for (nint w = 0; view == 0 && (w = Native.FindWindowEx(0, w, "WorkerW", null)) != 0;) view = Native.FindWindowEx(w, 0, "SHELLDLL_DefView", null);
        if (view == 0) return;
        Native.PostMessage(view, 0x111, 0x7402, 0);
        iconsHidden = !(iconsHidden ?? AreIconsHidden);
    }

    private static void PickColor(AppModel m)
    {
        m.RequestClose();
        After(() => ScreenPicker.Show(false, (shot, r) =>
        {
            var c = shot.GetPixel(r.X, r.Y);
            var hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            m.Clips.Write(hex);
            m.Show(new("eyedropper", "اللون اتنسخ", hex) { Sound = false, Color = (uint)(c.R << 16 | c.G << 8 | c.B) }, 4);
        }));
    }

    private static void ReadText(AppModel m)
    {
        m.RequestClose();
        After(() => ScreenPicker.Show(true, async (shot, r) =>
        {
            using var part = shot.Clone(r, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var text = await Recognize(part);
            if (text.Length == 0) { m.Show(new("text.viewfinder", "مفيش نص واضح") { Sound = false }, 3); return; }
            m.Clips.Write(text);
            m.Show(new("text.viewfinder", "النص اتنسخ") { DetailSymbol = "checkmark", Color = AppModel.Good, Sound = false }, 3);
        }));
    }

    /// <summary>Windows reads one language at a time, so the one that finds more is right.</summary>
    public static async Task<string> Recognize(Bitmap part)
    {
        // Screen text is small for it.
        using var big = new Bitmap(part, Math.Min(4000, part.Width * 2), Math.Min(4000, part.Height * 2));
        using var stream = new MemoryStream();
        big.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        using var picture = await (await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream.AsRandomAccessStream())).GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var best = "";
        foreach (var language in OcrEngine.AvailableRecognizerLanguages)
        {
            if (OcrEngine.TryCreateFromLanguage(language) is not { } engine) continue;
            var found = string.Join('\n', (await engine.RecognizeAsync(picture)).Lines.Select(l => l.Text));
            var isArabic = language.LanguageTag.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
            int Letters(string s) => s.Count(c => char.IsLetterOrDigit(c));
            // Arabic wins a near tie: only it can read Arabic, and the others see noise there.
            if (Letters(found) * (isArabic ? 1.3 : 1) > Letters(best)) best = found;
        }
        return best.Trim();
    }
}

/// <summary>A still picture of the display under the pointer, to pick a point or an area from.</summary>
public sealed class ScreenPicker : Window
{
    private readonly Bitmap shot;
    private readonly bool isArea;
    private readonly Action<Bitmap, System.Drawing.Rectangle> done;
    private readonly BitmapSource picture;
    private Point at = new(-100, -100);
    private Point? from;
    private bool picked;

    public static void Show(bool area, Action<Bitmap, System.Drawing.Rectangle> done)
    {
        var f = Native.Monitor(Native.MonitorFromPoint(Native.Cursor, 2)).Monitor;
        var shot = new Bitmap(f.Right - f.Left, f.Bottom - f.Top);
        using (var g = System.Drawing.Graphics.FromImage(shot)) g.CopyFromScreen(f.Left, f.Top, 0, 0, shot.Size);
        var w = new ScreenPicker(shot, area, done);
        Native.SetWindowPos(new WindowInteropHelper(w).EnsureHandle(), Native.Topmost, f.Left, f.Top, shot.Width, shot.Height, 0);
        w.Show();
        w.Activate();
    }

    private ScreenPicker(Bitmap s, bool area, Action<Bitmap, System.Drawing.Rectangle> act)
    {
        (shot, isArea, done) = (s, area, act);
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        Title = area ? "اختار جزء من الشاشة" : "اختار لون";
        var h = s.GetHbitmap();
        picture = Imaging.CreateBitmapSourceFromHBitmap(h, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        picture.Freeze();
        Native.DeleteObject(h);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Deactivated += (_, _) => { if (!picked) Close(); };
        Closed += (_, _) => { if (!picked) shot.Dispose(); };
        MouseRightButtonUp += (_, _) => Close();
    }

    private System.Drawing.Point Pixel(Point p) => new(Math.Clamp((int)(p.X * shot.Width / Math.Max(1, ActualWidth)), 0, shot.Width - 1), Math.Clamp((int)(p.Y * shot.Height / Math.Max(1, ActualHeight)), 0, shot.Height - 1));

    protected override void OnRender(DrawingContext d)
    {
        var all = new Rect(0, 0, ActualWidth, ActualHeight);
        d.DrawImage(picture, all);
        if (isArea)
        {
            var hole = from is { } a ? new Rect(a, at) : Rect.Empty;
            d.DrawGeometry(Palette.Hex(0, 0.4), null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(hole)));
            if (!hole.IsEmpty) d.DrawRectangle(null, new Pen(Brushes.White, 1.5), hole);
            return;
        }
        // A lens beside the pointer, with the pixel under it in the middle.
        var p = Pixel(at);
        const int around = 7;
        const double side = 126;
        var o = new Point(at.X + 24 + side > ActualWidth ? at.X - 24 - side : at.X + 24, at.Y + 24 + side > ActualHeight ? at.Y - 24 - side : at.Y + 24);
        double cell = side / (2 * around + 1), sx = ActualWidth / shot.Width, sy = ActualHeight / shot.Height;
        var lens = new Rect(o, new Size(side, side));
        d.PushClip(new RectangleGeometry(lens, 16, 16));
        d.DrawRectangle(Brushes.Black, null, lens);
        d.PushTransform(new MatrixTransform(cell / sx, 0, 0, cell / sy, o.X - (p.X - around) * cell, o.Y - (p.Y - around) * cell));
        d.DrawImage(picture, all);
        d.Pop();
        d.Pop();
        d.DrawRoundedRectangle(null, new Pen(Brushes.White, 2), lens, 16, 16);
        d.DrawRectangle(null, new Pen(Brushes.White, 1.5), new(o.X + around * cell, o.Y + around * cell, cell, cell));
    }

    protected override void OnMouseMove(MouseEventArgs e) { at = e.GetPosition(this); InvalidateVisual(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { from = at = e.GetPosition(this); CaptureMouse(); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (from is not { } start) return;
        ReleaseMouseCapture();
        System.Drawing.Point a = Pixel(start), b = Pixel(e.GetPosition(this));
        var r = isArea ? System.Drawing.Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) : new(b.X, b.Y, 1, 1);
        from = null;
        if (isArea && (r.Width < 6 || r.Height < 6)) { InvalidateVisual(); return; }
        picked = true;
        Close();
        done(shot, r);
    }
}
