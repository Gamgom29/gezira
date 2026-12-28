using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Gezira;

/// <summary>The island's shape hanging from the top edge, with corners flaring outwards, and what is inside it.</summary>
public sealed class Shell : Panel
{
    private static DependencyProperty Number(string name) => DependencyProperty.Register(name, typeof(double), typeof(Shell), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty WideProperty = Number("Wide"), TallProperty = Number("Tall"), FlareProperty = Number("Flare"), RadiusProperty = Number("Radius"), ShadowProperty = Number("Shadow");

    /// <summary>Everything that is cut to the shape.</summary>
    public Grid Inside { get; } = new();
    public UIElement? Line { get; }
    public Brush Fill = Brushes.Black;

    public Shell(UIElement line)
    {
        Line = line;
        Children.Add(Inside);
        Children.Add(line);
    }

    private double Get(DependencyProperty p) => Math.Max(0, (double)GetValue(p));

    public static Geometry Shape(double middle, double w, double h, double flare, double radius)
    {
        double l = middle - w / 2, r = middle + w / 2;
        radius = Math.Min(radius, h / 2); flare = Math.Min(flare, h / 2);
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(new(l - flare, 0), true, true);
            s.QuadraticBezierTo(new(l, 0), new(l, flare), true, true);
            s.LineTo(new(l, h - radius), true, true);
            s.QuadraticBezierTo(new(l, h), new(l + radius, h), true, true);
            s.LineTo(new(r - radius, h), true, true);
            s.QuadraticBezierTo(new(r, h), new(r, h - radius), true, true);
            s.LineTo(new(r, flare), true, true);
            s.QuadraticBezierTo(new(r, 0), new(r + flare, 0), true, true);
        }
        g.Freeze();
        return g;
    }

    protected override Size MeasureOverride(Size s) { foreach (UIElement c in Children) c.Measure(s); return new(double.IsInfinity(s.Width) ? 0 : s.Width, double.IsInfinity(s.Height) ? 0 : s.Height); }

    protected override Size ArrangeOverride(Size s)
    {
        Inside.Arrange(new(s));
        Inside.Clip = Shape(s.Width / 2, Get(WideProperty), Get(TallProperty), Get(FlareProperty), Get(RadiusProperty));
        Line?.Arrange(new(s.Width / 2 - Get(WideProperty) / 2, 0, Get(WideProperty), Get(TallProperty)));
        return s;
    }

    protected override void OnRender(DrawingContext d)
    {
        double x = ActualWidth / 2, w = Get(WideProperty), h = Get(TallProperty), f = Get(FlareProperty), r = Get(RadiusProperty), shadow = Get(ShadowProperty);
        if (shadow > 0.01)
            for (var i = 9; i >= 1; i--) d.DrawGeometry(null, new Pen(Palette.Hex(0, Math.Round(0.035 * shadow, 3)), i * 3.6) { LineJoin = PenLineJoin.Round }, Shape(x, w, h + 4, 0.1, r));
        // A hair around the shape holds the line, which keeps it readable on any wallpaper.
        d.DrawGeometry(Fill, shadow < 0.5 ? new Pen(Brushes.Black, 2) : null, Shape(x, w, h, f, r));
    }
}

/// <summary>The transparent window at the top of the main display. It decides when the island opens and closes.</summary>
public sealed class IslandWindow : Window
{
    private readonly AppModel m;
    private readonly Shell shell;
    private readonly Grid closed = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top }, open = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    private Ui closedUi, openUi;
    private readonly DispatcherTimer watch = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) }, clean = new() { Interval = TimeSpan.FromMilliseconds(480) };
    private Presentation shown = Presentation.Idle;
    private Size size;
    private nint handle, monitor, before;
    private double scale = 1;
    private DateTime? inside, outside;
    private Native.POINT rest;
    /// <summary>A click at the edge was meant for the window below, so the island waits until the pointer has left.</summary>
    private bool wasClicked;
    private int beat;
    private bool passes, covered, dropping;
    /// <summary>The page is built and only has to be shown.</summary>
    private bool isReady;
    private bool hidden;
    /// <summary>What is written in the closed island, which fades apart from the island itself.</summary>
    private readonly Grid words = new();
    /// <summary>Opened by the shortcut: it stays until Esc, the shortcut again, or a click elsewhere, wherever the pointer is.</summary>
    private bool held;
    /// <summary>Measured without following the pointer.</summary>
    public bool IsBench { get; init; }
    private (int, int, int, int) placed;
    public Action<string> OnMessage = _ => { };

    public IslandWindow(AppModel model)
    {
        m = model;
        Title = "Gezira";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        // Not AllowsTransparency: with it every frame is copied back from the graphics card. See Native.MakeClear.
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        AllowDrop = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = Ui.Font;
        UseLayoutRounding = true;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

        closedUi = openUi = new(m, Palette.Dark);
        shell = new Shell(new HorizonLine(m));
        closed.Children.Add(words);
        shell.Inside.Children.Add(closed);
        shell.Inside.Children.Add(open);
        Content = shell;
        closed.FlowDirection = open.FlowDirection = FlowDirection.RightToLeft;
        open.RenderTransformOrigin = new(0.5, 0);
        open.RenderTransform = new ScaleTransform(1, 1);

        m.RequestClose = CloseIsland;
        m.Updated += Update;
        m.SetShortcut = SetShortcut;
        watch.Tick += (_, _) => Watch();
        clean.Tick += (_, _) => { clean.Stop(); if (m.IsOpen) return; openUi.Close(); open.Children.Clear(); isReady = false; Place(); Prepare(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { CloseIsland(); e.Handled = true; } };
        PreviewMouseDown += (_, e) => { if (Has<TextBox>(e.OriginalSource) || Has<IKeyBoard>(e.OriginalSource)) TakeKeyboard(); };
        Deactivated += (_, _) => { held = false; Keyboard.ClearFocus(); m.Games.Pause(); };
        DragEnter += (_, e) => Drag(e);
        DragOver += (_, e) => Drag(e);
        DragLeave += (_, _) => { m.IsDropTargeted = false; dropping = false; m.Notify(); };
        Drop += (_, e) =>
        {
            m.IsDropTargeted = false; dropping = false;
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) m.AddFiles(files);
            m.Notify();
        };
    }

    private static bool Has<T>(object source)
    {
        for (var d = source as DependencyObject; d is not null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d)) if (d is T) return true;
        return false;
    }

    private void Drag(DragEventArgs e)
    {
        var files = e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(Pages.OwnFile) is null;
        e.Effects = files ? DragDropEffects.Copy | (e.AllowedEffects & DragDropEffects.Link) : DragDropEffects.None;
        if (files) e.Effects = (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.Link;
        e.Handled = true;
        if (!files || dropping) return;
        dropping = true;
        m.IsDropTargeted = true;
        m.Tab = Tab.Files;
        if (!m.IsOpen) OpenIsland(); else m.Notify();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        handle = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(handle, Native.GWL_EXSTYLE, Native.GetWindowLong(handle, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        var source = HwndSource.FromHwnd(handle)!;
        source.AddHook(Hook);
        source.CompositionTarget!.BackgroundColor = Colors.Transparent;
        Native.MakeClear(handle);
        Native.AddClipboardFormatListener(handle);
        Place();
        Update();
        if (!IsBench) watch.Start();
        Prepare();
    }

    private nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        switch (msg)
        {
            case Native.WM_MOUSEACTIVATE: if (!IsActive) { handled = true; return 3; } break;
            case Native.WM_HOTKEY: ToggleFromKeyboard(); handled = true; break;
            case Native.WM_CLIPBOARDUPDATE: m.Clips.Check(); break;
            case Native.WM_DISPLAYCHANGE or Native.WM_DPICHANGED: placed = default; Dispatcher.BeginInvoke(DispatcherPriority.Background, Place); break;
        }
        return 0;
    }

    private bool SetShortcut(Shortcut s)
    {
        Native.UnregisterHotKey(handle, 1);
        // 0x4000: holding the keys down counts once.
        return !s.IsEnabled || Native.RegisterHotKey(handle, 1, s.Modifiers | 0x4000, s.Key);
    }

    /// <summary>On the main display. It has the open size from the start, because changing the size of a window costs a frame just when the motion begins.</summary>
    private void Place()
    {
        monitor = Native.MonitorFromPoint(default, 1);
        var f = Native.Monitor(monitor).Monitor;
        Native.GetDpiForMonitor(monitor, 0, out var dpi, out _);
        scale = Math.Max(96, dpi) / 96.0;
        m.Screen = new((f.Right - f.Left) / scale, (f.Bottom - f.Top) / scale);
        var width = Math.Min(m.Screen.Width, Math.Max(m.OpenSize.Width, Math.Min(m.Screen.Width - 80, 1040)) + 80);
        var height = Math.Max(m.OpenSize.Height, size.Height) + 40;
        var w = (int)Math.Round(width * scale);
        var to = (f.Left + (f.Right - f.Left - w) / 2, f.Top, w, (int)Math.Round(height * scale));
        if (to == placed) return;
        placed = to;
        Native.SetWindowPos(handle, Native.Topmost, to.Item1, to.Item2, to.Item3, to.Item4, Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    // Looks

    private void Update()
    {
        var p = m.Presentation;
        var to = m.IslandSize;
        if (p != Presentation.Open)
        {
            var key = p == Presentation.Alert ? m.Alert!.Id.ToString() : p.ToString();
            if (!Equals(closed.Tag, key))
            {
                closed.Tag = key;
                closedUi.Close();
                closedUi = new(m, Palette.Dark);
                words.Children.Clear();
                words.Children.Add(p switch { Presentation.Alert => Pages.Alert(closedUi, m.Alert!), Presentation.Live => Pages.Live(closedUi), _ => Pages.Idle(closedUi) });
                Fade(closed, 0, 1, 0.2);
            }
            closed.Width = to.Width;
            closed.Height = m.Notch.Height;
        }
        // The words would be cut to slices in the line.
        var hides = m.IsTucked && p is not Presentation.Alert;
        if (hides != hidden) { hidden = hides; Fade(words, words.Opacity, hides ? 0 : 1, hides ? 0.12 : 0.25); }
        closedUi.Refresh();
        if (m.IsOpen)
        {
            openUi.Refresh();
            open.Width = to.Width; open.Height = to.Height;
        }
        shell.Line!.Visibility = m.Prefs.Horizon && p != Presentation.Open ? Visibility.Visible : Visibility.Collapsed;
        if (p == shown && to == size) return;
        var opens = p == Presentation.Open;
        // Dragging the YouTube page's corner follows the pointer.
        var moves = shown != p || !(opens && m is { Tab: Tab.Media, Media: MediaPage.Youtube });
        if (opens || shown == Presentation.Open) { size = new(Math.Max(to.Width, size.Width), Math.Max(to.Height, size.Height)); Place(); }
        shown = p;
        size = to;
        var (seconds, damping) = opens ? (0.5, 0.82) : (0.42, 1.0);
        Spring.Move(shell, Shell.WideProperty, to.Width, moves, seconds, damping);
        Spring.Move(shell, Shell.TallProperty, to.Height, moves, seconds, damping);
        Spring.Move(shell, Shell.FlareProperty, opens ? AppModel.Flare : 6, moves, seconds, 1);
        Spring.Move(shell, Shell.RadiusProperty, opens ? 34 : 11, moves, seconds, 1);
        Spring.Move(shell, Shell.ShadowProperty, opens ? 1 : 0, moves, 0.3, 1);
    }

    private static void Fade(UIElement e, double from, double to, double seconds)
    {
        if (Ui.ReducesMotion) seconds = Math.Min(seconds, 0.1);
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)));
    }

    private static Brush Filled(Look look) => look switch { Look.White => Palette.Hex(0xF7F7F9), Look.Glass => Palette.Hex(0x0B0C10, 0.82), _ => Brushes.Black };

    /// <summary>The island as it looks once every motion is over, for pictures.</summary>
    public static FrameworkElement Still(AppModel m)
    {
        var u = new Ui(m, m.IsOpen && m.Prefs.Look == Look.White ? Palette.Light : Palette.Dark);
        var (p, to) = (m.Presentation, m.IslandSize);
        var open = p == Presentation.Open;
        var shell = new Shell(new HorizonLine(m) { Visibility = m.Prefs.Horizon && !open ? Visibility.Visible : Visibility.Collapsed }) { Fill = open ? Filled(m.Prefs.Look) : Brushes.Black };
        var page = new Grid { Width = to.Width, Height = open ? to.Height : m.Notch.Height, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, FlowDirection = FlowDirection.RightToLeft };
        page.Children.Add(p switch { Presentation.Open => Pages.Open(u), Presentation.Alert => Pages.Alert(u, m.Alert!), Presentation.Live => Pages.Live(u), _ => Pages.Idle(u) });
        if (m.IsTucked && (p is Presentation.Idle or Presentation.Live)) page.Opacity = 0;
        shell.Inside.Children.Add(page);
        foreach (var (k, v) in new[] { (Shell.WideProperty, to.Width), (Shell.TallProperty, to.Height), (Shell.FlareProperty, open ? AppModel.Flare : 6), (Shell.RadiusProperty, open ? 34 : 11), (Shell.ShadowProperty, open ? 1 : 0) }) shell.SetValue(k, v);
        return shell;
    }

    private void BuildOpen()
    {
        openUi.Close();
        openUi = new(m, m.Prefs.Look == Look.White ? Palette.Light : Palette.Dark);
        open.Children.Clear();
        open.Children.Add(Pages.Open(openUi));
        isReady = true;
        openUi.OnChange(() => m.Prefs.Look, _ => Dispatcher.BeginInvoke(() => { BuildOpen(); if (m.IsOpen) Paint(Filled(m.Prefs.Look)); }));
    }

    private void Paint(Brush fill) { shell.Fill = fill; shell.InvalidateVisual(); }

    /// <summary>Builds the page while nobody waits for it, so that opening only has to show it. Not the pages that start something.</summary>
    private void Prepare() => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
    {
        if (m.IsOpen || isReady || clean.IsEnabled || m.Tab is Tab.Camera or Tab.Games || m is { Tab: Tab.Media, Media: MediaPage.Youtube }) return;
        BuildOpen();
        (open.Width, open.Height) = (m.OpenSize.Width, m.OpenSize.Height);
        open.Visibility = Visibility.Hidden;
    });

    // Opening and closing

    public void OpenIsland()
    {
        inside = null;
        clean.Stop();
        m.Opened();
        if (isReady) openUi.Refresh(); else BuildOpen();
        open.Visibility = Visibility.Visible;
        Paint(Filled(m.Prefs.Look));
        Fade(closed, closed.Opacity, 0, 0.12);
        Fade(open, 0, 1, 0.22);
        if (!Ui.ReducesMotion)
        {
            var a = new DoubleAnimation(0.95, 1, TimeSpan.FromSeconds(0.45)) { EasingFunction = new Spring { Damping = 0.9 } };
            open.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            open.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        Update();
    }

    public void CloseIsland()
    {
        if (!m.IsOpen) return;
        inside = outside = null;
        held = false;
        var active = IsActive;
        Keyboard.ClearFocus();
        clean.Start();
        m.Closed();
        closed.Tag = null;
        Fade(open, open.Opacity, 0, 0.16);
        Update();
        shell.Fill = Brushes.Black;
        // Hand the keyboard back to the user's app.
        if (active && before != 0 && Native.IsWindow(before)) Native.SetForegroundWindow(before);
        before = 0;
    }

    public void TakeKeyboard()
    {
        if (IsActive) return;
        before = Native.GetForegroundWindow();
        Activate();
        Native.SetForegroundWindow(handle);
    }

    /// <summary>Opens today with the cursor in the task field, or closes it again.</summary>
    public void ToggleFromKeyboard()
    {
        if (m.IsOpen && held) { CloseIsland(); return; }
        m.Tab = Tab.Home; m.ShowsWeek = false; m.Reading = null;
        if (!m.IsOpen) OpenIsland();
        TakeKeyboard();
        held = true;
        // Once the field is on screen.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (held) { m.WantsTaskField++; m.Notify(); } });
    }

    /// <summary>True when the pointer is over the visible shape, `margin` points around it included.</summary>
    private bool IsInside(double margin)
    {
        var p = Native.Cursor;
        var f = Native.Monitor(monitor).Monitor;
        double x = Math.Abs(p.X - (f.Left + f.Right) / 2.0) / scale, y = (p.Y - f.Top) / scale;
        return y >= -2 && x <= m.IslandSize.Width / 2 + margin && y <= Math.Max(4, m.IslandSize.Height + margin);
    }

    /// <summary>Typing keeps the island open even when the pointer wanders off.</summary>
    private bool IsTyping => IsActive && Keyboard.FocusedElement is TextBox;

    /// <summary>Drawn back, nothing of it is in the way: clicks go to the window below, and it opens only when the pointer rests at the very edge of the screen.</summary>
    private void WatchTucked()
    {
        var p = Native.Cursor;
        var f = Native.Monitor(monitor).Monitor;
        var atEdge = !covered && p.Y <= f.Top + 1 && p.Y >= f.Top - 2 && Math.Abs(p.X - (f.Left + f.Right) / 2.0) / scale <= m.IslandSize.Width / 2;
        var button = Native.ButtonDown;
        if (!atEdge) { inside = null; wasClicked = false; Pass(true); return; }
        if (inside is null || Math.Abs(p.X - rest.X) > 6 * scale) { inside = DateTime.Now; rest = p; }
        var rested = (DateTime.Now - inside.Value).TotalMilliseconds;
        // Held at the edge it may be a file on its way in.
        if (button) { wasClicked = true; Pass(rested < 300); return; }
        Pass(true);
        if (!wasClicked && rested >= 400) OpenIsland();
    }

    /// <summary>Whether clicks go through to the apps below.</summary>
    private void Pass(bool through)
    {
        if (passes == through) return;
        passes = through;
        var style = Native.GetWindowLong(handle, Native.GWL_EXSTYLE);
        Native.SetWindowLong(handle, Native.GWL_EXSTYLE, passes ? style | Native.WS_EX_TRANSPARENT : style & ~(nint)Native.WS_EX_TRANSPARENT);
    }

    private void Watch()
    {
        if (beat % 4 == 0)
        {
            var f = Native.Monitor(monitor).Monitor;
            int middle = (f.Left + f.Right) / 2, half = (int)(m.Notch.Width / 2 * scale);
            var below = Native.HasWindowIn(new() { Left = middle - half, Right = middle + half, Top = f.Top, Bottom = f.Top + (int)(m.Notch.Height * scale) }, handle);
            if (below != m.HasWindowBelow) { m.HasWindowBelow = below; m.Notify(); }
        }
        if (++beat % 10 == 0)
        {
            // A film or a game keeps the whole display, except for an alert.
            var now = !m.IsOpen && m.Alert is null && Native.IsFullscreen(monitor);
            if (now != covered) { covered = now; shell.Visibility = covered ? Visibility.Hidden : Visibility.Visible; }
            // Other windows that are always on top can come in front of it.
            if (beat % 40 == 0 && !covered) Native.SetWindowPos(handle, Native.Topmost, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }
        if (m.IsTucked && !m.IsOpen) { WatchTucked(); return; }
        var over = !covered && IsInside(m.IsOpen ? 6 : 0);
        // Everything outside the shape must stay clickable for the apps below, its shadow too.
        Pass(!over);
        var button = Native.ButtonDown;
        if (over)
        {
            outside = null;
            if (m.IsOpen || button) { inside = null; return; }
            // A short wait, so that passing by to a title bar does not open it.
            inside ??= DateTime.Now;
            if ((DateTime.Now - inside.Value).TotalMilliseconds >= 130) OpenIsland();
            return;
        }
        inside = null;
        if (!m.IsOpen) return;
        if (button && held && !dropping) held = false;
        if (m.IsPinned || held || dropping || button || IsTyping) { outside = null; return; }
        outside ??= DateTime.Now;
        if ((DateTime.Now - outside.Value).TotalMilliseconds >= 280) CloseIsland();
    }

}

/// <summary>Something in a page that needs the keyboard when it is clicked, besides text fields.</summary>
public interface IKeyBoard;
