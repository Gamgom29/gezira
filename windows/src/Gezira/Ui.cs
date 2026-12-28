using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Gezira;

/// <summary>The island's colours. It has its own light or dark look, which the user sets apart from the system's.</summary>
public sealed class Palette
{
    // Before the palettes, which are made of what it holds.
    private static readonly Dictionary<Color, SolidColorBrush> Made = [];
    public static readonly Palette Dark = new(true), Light = new(false);
    public bool IsDark { get; }
    public Brush Ink { get; }
    public Brush Ink2 { get; }
    public Brush Card { get; }
    public Brush Raised { get; }
    public Brush Track { get; }
    public Brush Good { get; }
    public Brush Bad { get; }
    public Brush Task { get; }
    /// <summary>Text on top of a filled accent.</summary>
    public Brush OnAccent { get; }
    public static readonly Brush Clear = Brushes.Transparent;

    private Palette(bool dark)
    {
        IsDark = dark;
        Ink = Of(0xFFFFFF, 0x15161A);
        Ink2 = Of(0xFFFFFF, 0x15161A, 0.74, 0.68);
        Card = Of(0xFFFFFF, 0x15161A, 0.075, 0.05);
        Raised = Of(0xFFFFFF, 0x15161A, 0.12, 0.09);
        Track = Of(0xFFFFFF, 0x15161A, 0.18, 0.15);
        Good = Of(0x5FD08A, 0x17804A);
        Bad = Of(0xFF6B62, 0xC8322A);
        Task = Of(0xFF8AA0, 0xC2304F);
        OnAccent = Of(0x000000, 0xFFFFFF);
    }

    public Brush Of(uint dark, uint light, double darkAlpha = 1, double lightAlpha = 1) => IsDark ? Hex(dark, darkAlpha) : Hex(light, lightAlpha);

    /// <summary>The island takes the colour of the sky at this part of the day.</summary>
    public Brush Sky(Prayer p) => p switch
    {
        Prayer.Fajr => Of(0x8FA8FF, 0x3A55C4), Prayer.Sunrise => Of(0x6CC8FF, 0x0F6FA8), Prayer.Dhuhr => Of(0xFFD466, 0x8A6100),
        Prayer.Asr => Of(0xFFB04D, 0x9A5700), Prayer.Maghrib => Of(0xFF8466, 0xB8401F), _ => Of(0xA996FF, 0x6446C8),
    };

    public static SolidColorBrush Solid(Color c)
    {
        if (Made.TryGetValue(c, out var b)) return b;
        if (Made.Count > 2000) Made.Clear();
        b = new SolidColorBrush(c);
        b.Freeze();
        return Made[c] = b;
    }
    public static Color Rgb(uint hex, double alpha = 1) => Color.FromArgb((byte)Math.Round(alpha * 255), (byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
    public static Brush Hex(uint hex, double alpha = 1) => Solid(Rgb(hex, alpha));
    public static Color Of(Rgb c, double alpha = 1) => Color.FromArgb((byte)Math.Round(alpha * 255), (byte)Math.Round(c.R * 255), (byte)Math.Round(c.G * 255), (byte)Math.Round(c.B * 255));
    public static Brush Fade(Brush b, double alpha)
    {
        var c = ((SolidColorBrush)b).Color;
        return Solid(Color.FromArgb((byte)Math.Round(c.A * alpha), c.R, c.G, c.B));
    }
}

/// <summary>A row or a column with a gap. Children with `Grow` share the room that is left.</summary>
public sealed class Flex : Panel
{
    public static readonly DependencyProperty GrowProperty = DependencyProperty.RegisterAttached("Grow", typeof(double), typeof(Flex),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentMeasure));
    public static void SetGrow(DependencyObject o, double v) => o.SetValue(GrowProperty, v);
    public static double GetGrow(DependencyObject o) => (double)o.GetValue(GrowProperty);

    public bool IsRow { get; init; }
    public double Gap { get; init; }

    private double Main(Size s) => IsRow ? s.Width : s.Height;
    private double Cross(Size s) => IsRow ? s.Height : s.Width;
    private Size Make(double main, double cross) => IsRow ? new(main, cross) : new(cross, main);
    private double[] sizes = [];

    protected override Size MeasureOverride(Size room)
    {
        sizes = new double[InternalChildren.Count];
        double used = 0, cross = 0, grow = 0;
        var shown = 0;
        for (var i = 0; i < sizes.Length; i++)
        {
            var c = InternalChildren[i];
            if (c.Visibility == Visibility.Collapsed) { c.Measure(room); continue; }
            shown++;
            if (GetGrow(c) > 0) { grow += GetGrow(c); continue; }
            c.Measure(Make(Math.Max(0, Main(room) - used - Gap * (shown - 1)), Cross(room)));
            used += sizes[i] = Main(c.DesiredSize);
            cross = Math.Max(cross, Cross(c.DesiredSize));
        }
        used += Gap * Math.Max(0, shown - 1);
        var left = Math.Max(0, Main(room) - used);
        for (var i = 0; grow > 0 && i < sizes.Length; i++)
        {
            var c = InternalChildren[i];
            var g = GetGrow(c);
            if (g <= 0 || c.Visibility == Visibility.Collapsed) continue;
            var endless = double.IsInfinity(left);
            c.Measure(Make(endless ? double.PositiveInfinity : left * g / grow, Cross(room)));
            sizes[i] = endless ? Main(c.DesiredSize) : left * g / grow;
            used += sizes[i];
            cross = Math.Max(cross, Cross(c.DesiredSize));
        }
        return Make(Math.Min(used, Main(room)), cross);
    }

    protected override Size ArrangeOverride(Size size)
    {
        double grow = 0, used = 0;
        var shown = 0;
        for (var i = 0; i < sizes.Length; i++)
        {
            var c = InternalChildren[i];
            if (c.Visibility == Visibility.Collapsed) continue;
            shown++;
            if (GetGrow(c) > 0) grow += GetGrow(c); else used += sizes[i];
        }
        var left = Math.Max(0, Main(size) - used - Gap * Math.Max(0, shown - 1));
        double at = 0;
        for (var i = 0; i < sizes.Length; i++)
        {
            var c = InternalChildren[i];
            if (c.Visibility == Visibility.Collapsed) { c.Arrange(default); continue; }
            var g = GetGrow(c);
            var m = g > 0 ? left * g / grow : sizes[i];
            c.Arrange(IsRow ? new Rect(at, 0, m, size.Height) : new Rect(0, at, size.Width, m));
            at += m + Gap;
        }
        return size;
    }
}

/// <summary>A button with nothing but its content, a fill and a hover.</summary>
public sealed class Tap : Button
{
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(Tap));
    public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    /// <summary>Shown under the pointer instead of dimming the button.</summary>
    public Brush? HoverFill { get; set; }
    public bool Dims { get; set; } = true;
    private Brush? fill;
    private static readonly ControlTemplate Plain = MakeTemplate();

    /// <summary>A button is called what is written on it, unless it has a name of its own.</summary>
    private sealed class Peer(Tap owner) : System.Windows.Automation.Peers.ButtonAutomationPeer(owner)
    {
        protected override string GetNameCore()
        {
            if (AutomationProperties.GetName(owner) is { Length: > 0 } name) return name;
            var words = new List<string>();
            // The private range holds the glyphs of the icons.
            void Read(DependencyObject o)
            {
                if (o is TextBlock { Text.Length: > 0 } t && !(char.IsSurrogate(t.Text[0]) || t.Text[0] is >= '\uE000' and <= '\uF8FF')) words.Add(t.Text);
                for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Read(VisualTreeHelper.GetChild(o, i));
            }
            Read(owner);
            return string.Join(' ', words);
        }
    }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    public Tap()
    {
        Template = Plain;
        Background = Palette.Clear;
        BorderThickness = default;
        Padding = default;
        Cursor = Cursors.Arrow;
        FocusVisualStyle = Focused;
        SnapsToDevicePixels = true;
        MouseEnter += (_, _) => Paint();
        MouseLeave += (_, _) => Paint();
        IsEnabledChanged += (_, _) => Paint();
    }

    private static readonly Style Focused = MakeFocus();
    private static Style MakeFocus()
    {
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.BorderBrushProperty, Palette.Hex(0x3E8BFF));
        f.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        f.SetValue(MarginProperty, new Thickness(-2));
        var s = new Style(typeof(Control));
        s.Setters.Add(new Setter(TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = f }));
        return s;
    }

    private static ControlTemplate MakeTemplate()
    {
        var b = new FrameworkElementFactory(typeof(Border));
        b.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Background)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        b.SetBinding(Border.CornerRadiusProperty, new System.Windows.Data.Binding(nameof(Radius)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        b.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding(nameof(Padding)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var p = new FrameworkElementFactory(typeof(ContentPresenter));
        p.SetBinding(HorizontalAlignmentProperty, new System.Windows.Data.Binding(nameof(HorizontalContentAlignment)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        p.SetBinding(VerticalAlignmentProperty, new System.Windows.Data.Binding(nameof(VerticalContentAlignment)) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        b.AppendChild(p);
        return new ControlTemplate(typeof(Tap)) { VisualTree = b };
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsPressedProperty) Paint();
    }

    public void SetFill(Brush b) { fill = b; Paint(); }

    private void Paint()
    {
        Background = IsMouseOver && HoverFill is { } h ? h : fill ?? Palette.Clear;
        Opacity = !IsEnabled ? 0.4 : IsPressed ? 0.6 : IsMouseOver && Dims && HoverFill is null ? 0.85 : 1;
    }

    // A click must not take the keyboard from the user's app, so the button accepts focus only in a window that already has it.
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        Focusable = Window.GetWindow(this)?.IsActive == true;
        base.OnPreviewMouseDown(e);
    }
    protected override void OnPreviewMouseUp(MouseButtonEventArgs e) { base.OnPreviewMouseUp(e); Focusable = true; }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); if (!IsMouseCaptured) Focusable = true; }
}

/// <summary>Builds the interface and keeps it up to date. `Live` values are read again whenever the model changes and applied only when they differ;
/// a `Slot` is built again when its key does.</summary>
public sealed class Ui
{
    public AppModel M { get; }
    public Palette C { get; }
    private readonly List<Action> live = [];
    private readonly List<Action> done = [];
    private bool isOver;

    public Ui(AppModel model, Palette palette) { M = model; C = palette; }

    public static readonly FontFamily Font = new(new Uri("pack://application:,,,/"), "./Fonts/#IBM Plex Sans Arabic, Segoe UI");
    /// <summary>Has every mark of the Uthmani script.</summary>
    public static readonly FontFamily Quran = new("Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Segoe UI");
    /// <summary>Pictures for checking are taken without waiting for any motion.</summary>
    public static bool IsStill;
    public static bool ReducesMotion => IsStill || !SystemParameters.ClientAreaAnimation;

    public Brush Sky => C.Sky(M.Schedule.Period(M.Now));

    // Keeping up to date

    public void Refresh() { for (var i = 0; i < live.Count && !isOver; i++) live[i](); }
    public void Close() { if (isOver) return; isOver = true; foreach (var d in done) d(); done.Clear(); live.Clear(); }
    public void Done(Action a) => done.Add(a);

    public void Live<T>(Func<T> get, Action<T> set)
    {
        var last = get();
        set(last);
        live.Add(() =>
        {
            var v = get();
            if (EqualityComparer<T>.Default.Equals(v, last)) return;
            last = v;
            set(v);
        });
    }

    /// <summary>Runs `act` when the value changes, but not at first.</summary>
    public void OnChange<T>(Func<T> get, Action<T> act) { var first = true; Live(get, v => { if (first) first = false; else act(v); }); }

    public Decorator Slot<T>(Func<T> key, Func<Ui, UIElement?> build, bool fades = false)
    {
        var host = new Decorator();
        Ui? inner = null;
        Live(key, _ =>
        {
            var isFirst = inner is null;
            inner?.Close();
            inner = new Ui(M, C);
            host.Child = build(inner);
            host.Visibility = host.Child is null ? Visibility.Collapsed : Visibility.Visible;
            if (fades && !isFirst && !ReducesMotion && host.Child is { } c) c.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        });
        live.Add(() => inner!.Refresh());
        Done(() => inner!.Close());
        return host;
    }

    public Decorator If(Func<bool> on, Func<Ui, UIElement?> build) => Slot(on, u => on() ? build(u) : null);

    // Pieces

    public static Flex H(double gap, params UIElement?[] children)
    {
        var f = new Flex { IsRow = true, Gap = gap };
        foreach (var c in children)
        {
            if (c is null) continue;
            if (c is FrameworkElement e && e.ReadLocalValue(FrameworkElement.VerticalAlignmentProperty) == DependencyProperty.UnsetValue) e.VerticalAlignment = VerticalAlignment.Center;
            f.Children.Add(c);
        }
        return f;
    }

    public static Flex V(double gap, params UIElement?[] children)
    {
        var f = new Flex { Gap = gap };
        foreach (var c in children) if (c is not null) f.Children.Add(c);
        return f;
    }

    public static Grid Z(params UIElement?[] children)
    {
        var g = new Grid();
        foreach (var c in children) if (c is not null) g.Children.Add(c);
        return g;
    }

    /// <summary>Equal columns, or rows of `columns`.</summary>
    public static UniformGrid Cells(int columns, params IEnumerable<UIElement> children)
    {
        var g = new UniformGrid { Columns = columns };
        foreach (var c in children) g.Children.Add(c);
        return g;
    }

    public static FrameworkElement Spacer() { var b = new Border { MinWidth = 0 }; Flex.SetGrow(b, 1); return b; }

    public TextBlock Text(string t, double size = 13, int weight = 500, Brush? color = null) => new()
    {
        Text = t, FontSize = size, FontWeight = FontWeight.FromOpenTypeWeight(weight), Foreground = color ?? C.Ink, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public TextBlock Text(Func<string> t, double size = 13, int weight = 500, Func<Brush>? color = null)
    {
        var b = Text("", size, weight);
        Live(t, v => b.Text = v);
        if (color is not null) Live(color, v => b.Foreground = v);
        return b;
    }

    public FrameworkElement Icon(string symbol, double size = 13, Brush? color = null) => Icons.Make(symbol, size, color ?? C.Ink);

    public FrameworkElement Icon(Func<string> symbol, double size, Func<Brush> color)
    {
        var host = new Decorator { VerticalAlignment = VerticalAlignment.Center };
        Live(() => (symbol(), color()), v => host.Child = Icons.Make(v.Item1, size, v.Item2));
        return host;
    }

    public Tap Tap(UIElement content, Action act, string? label = null)
    {
        var t = new Tap { Content = content };
        t.Click += (_, _) => { act(); M.Notify(); };
        if (label is not null) Label(t, label);
        return t;
    }

    public static void Label(FrameworkElement e, string label)
    {
        AutomationProperties.SetName(e, label);
        e.ToolTip = Tip(label);
    }
    private static ToolTip Tip(string s) => new()
    {
        Content = new TextBlock { Text = s, FontFamily = Font, FontSize = 12 }, FlowDirection = FlowDirection.RightToLeft, Padding = new(8, 4, 8, 4),
        Background = Palette.Hex(0x26272C), Foreground = Brushes.White, BorderBrush = Palette.Hex(0x45464D),
    };

    /// <summary>A capsule with words, an icon or both.</summary>
    public Tap Pill(string text, Action act, string? symbol = null, Brush? fill = null, Brush? color = null, double size = 12.5, int weight = 600, double height = 28, double pad = 12)
    {
        var ink = color ?? C.Ink;
        var t = Tap(H(5, symbol is null ? null : Icon(symbol, size, ink), text.Length == 0 ? null : Text(text, size, weight, ink)), act);
        AutomationProperties.SetName(t, text);
        t.Height = height;
        t.Padding = new(pad, 0, pad, 0);
        t.Radius = new(height / 2);
        t.HorizontalAlignment = HorizontalAlignment.Left;
        t.SetFill(fill ?? C.Raised);
        return t;
    }

    public Tap IconButton(Func<string> symbol, Func<string> label, Action act, double size = 13, double frame = 28, Func<Brush>? color = null)
    {
        var t = Tap(Icon(symbol, size, color ?? (() => C.Ink)), act);
        Live(label, v => Label(t, v));
        t.Width = t.Height = frame;
        t.Radius = new(frame / 2);
        t.HoverFill = C.Raised;
        return t;
    }
    public Tap IconButton(string symbol, string label, Action act, double size = 13, double frame = 28, Brush? color = null) =>
        IconButton(() => symbol, () => label, act, size, frame, () => color ?? C.Ink);

    public FrameworkElement CardTitle(string text, string symbol) => H(6, Icon(symbol, 12, C.Ink2), Text(text, 12, 500, C.Ink2));

    /// <summary>A thin upright line between the parts of a page.</summary>
    public FrameworkElement Rule() => new Border { Width = 1, Background = C.Track, Margin = new(0, 4, 0, 4), VerticalAlignment = VerticalAlignment.Stretch };

    public FrameworkElement Segments<T>(IReadOnlyList<T> items, Func<T> selected, Action<T> select, Func<T, string> title, Func<T, string?>? symbol = null) =>
        H(2, [.. items.Select(i => (UIElement)Slot(() => EqualityComparer<T>.Default.Equals(selected(), i), u =>
        {
            var on = EqualityComparer<T>.Default.Equals(selected(), i);
            var p = u.Pill(title(i), () => select(i), symbol?.Invoke(i), on ? C.Raised : Palette.Clear, on ? C.Ink : C.Ink2, 12);
            if (!on) p.HoverFill = C.Card;
            AutomationProperties.SetItemStatus(p, on ? "متحدد" : "");
            return p;
        }))]);

    public Ring Ring(Func<double> value, Func<Brush> color, double width = 6)
    {
        var r = new Ring { Line = width, FlowDirection = FlowDirection.LeftToRight };
        Live(color, v => { r.Color = v; r.InvalidateVisual(); });
        var first = true;
        Live(value, v => { r.Move(v, first); first = false; });
        return r;
    }

    /// <summary>A one-line text field with a hint. `submit` gets the text on Enter.</summary>
    public Border Field(string hint, Action<TextBox> submit, out TextBox box, string text = "", Action<string>? changed = null, double height = 25, double size = 12, bool ltr = false)
    {
        var b = box = new TextBox
        {
            Text = text, Background = Palette.Clear, BorderThickness = default, Foreground = C.Ink, CaretBrush = C.Ink, FontSize = size, Padding = default,
            VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = Palette.Hex(0x3E8BFF), FocusVisualStyle = null, ContextMenu = null,
            FlowDirection = ltr ? FlowDirection.LeftToRight : FlowDirection.RightToLeft,
        };
        AutomationProperties.SetName(b, hint);
        var h = Text(hint, size, 400, C.Ink2).Margin(2, 0, 2, 0);
        h.IsHitTestVisible = false;
        void Hint() => h.Visibility = b.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        Hint();
        b.TextChanged += (_, _) => { Hint(); changed?.Invoke(b.Text); };
        b.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; submit(b); M.Notify(); } };
        return new Border { Background = C.Raised, CornerRadius = new(height / 2), Height = height, Padding = new(10, 0, 10, 0), Child = Z(h, b) };
    }

    /// <summary>Scrolls without showing bars.</summary>
    /// <summary>A thin thumb with no arrows, in place of the light bar of Windows.</summary>
    private static readonly Style ThinBar = (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar">
          <Setter Property="Width" Value="10"/><Setter Property="MinWidth" Value="10"/>
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
            <Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb">
              <Border Background="#01000000"><Border Background="#55FFFFFF" CornerRadius="2.5" Width="5"/></Border>
            </ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);

    public static ScrollViewer Scroll(UIElement content, bool horizontal = false, bool shows = false)
    {
        var s = new ScrollViewer
        {
            Content = content, Focusable = false, PanningMode = PanningMode.Both,
            VerticalScrollBarVisibility = horizontal ? ScrollBarVisibility.Disabled : shows ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled,
        };
        if (shows) s.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), ThinBar);
        if (horizontal) s.PreviewMouseWheel += (_, e) => { s.ScrollToHorizontalOffset(s.HorizontalOffset - e.Delta); e.Handled = true; };
        return s;
    }

    public FrameworkElement Slider(Func<double> get, Action<double> set, string label, Func<Brush>? color = null)
    {
        var s = new Slide { Height = 18, Track = C.Track, FlowDirection = FlowDirection.LeftToRight, Set = v => { set(v); M.Notify(); }, Get = get };
        Label(s, label);
        Live(() => (get(), color?.Invoke() ?? C.Ink), v => { s.Value = v.Item1; s.Color = v.Item2; s.InvalidateVisual(); });
        return s;
    }

    /// <summary>A switch with the words before it.</summary>
    public FrameworkElement Toggle(string text, Func<bool> get, Action<bool> set, string? detail = null)
    {
        var knob = new Border { Width = 16, Height = 16, CornerRadius = new(8), Background = Brushes.White, Margin = new(2) };
        var body = new Border { Width = 36, Height = 20, CornerRadius = new(10), Child = knob };
        var t = Tap(H(10, V(1, Text(text, 13, 500), detail is null ? null : Text(detail, 11, 400, C.Ink2).Wrap()).Grow(), body), () => set(!get()));
        t.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(t, text);
        Live(get, on =>
        {
            body.Background = on ? Palette.Hex(0x34A862) : C.Track;
            // Leading is the right side here, like the rest of the page.
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            AutomationProperties.SetItemStatus(t, on ? "شغال" : "مقفول");
        });
        return t;
    }

    /// <summary>Fills the square whatever the shape of the picture is. Left to right, or it would be mirrored.</summary>
    public Border Picture(Func<ImageSource?> source, double side, double radius)
    {
        var i = new Border { Width = side, Height = side, CornerRadius = new(radius), FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
        Live(source, v => i.Background = v is null ? null : new ImageBrush(v) { Stretch = Stretch.UniformToFill });
        return i;
    }

    public FrameworkElement Artwork(Func<ImageSource?> image, double side, double radius)
    {
        var note = Icon("music.note", side * 0.4, C.Ink2).Center();
        Live(() => image() is null, none => note.Visibility = none ? Visibility.Visible : Visibility.Hidden);
        return new Border { Width = side, Height = side, CornerRadius = new(radius), Background = C.Raised, Child = Z(note, Picture(image, side, radius)) };
    }
}

public static class Fluent
{
    public static T Margin<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static T Size<T>(this T e, double w = double.NaN, double h = double.NaN) where T : FrameworkElement { e.Width = w; e.Height = h; return e; }
    public static T Center<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }
    public static T CenterX<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; return e; }
    /// <summary>Leading, which is the right side in the island.</summary>
    public static T Start<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
    public static T End<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
    public static T Top<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Top; return e; }
    public static T Bottom<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Bottom; return e; }
    public static T Tall<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Stretch; return e; }
    public static T Wide<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Stretch; return e; }
    public static T Grow<T>(this T e, double g = 1) where T : UIElement { Flex.SetGrow(e, g); return e; }
    public static T Ltr<T>(this T e) where T : FrameworkElement { e.FlowDirection = FlowDirection.LeftToRight; return e; }
    public static T With<T>(this T e, Action<T> a) { a(e); return e; }
    public static T Fade<T>(this T e, double o) where T : UIElement { e.Opacity = o; return e; }
    public static TextBlock Wrap(this TextBlock t, TextAlignment a = TextAlignment.Left) { t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = a; return t; }
    public static Border Card(this UIElement e, Brush fill, double radius = 14, double pad = 12) => new() { Child = e, Background = fill, CornerRadius = new(radius), Padding = new(pad) };
}

public sealed class Ring : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Ring), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Color = Brushes.White;
    public double Line = 6;

    public void Move(double v, bool atOnce)
    {
        v = Math.Clamp(v, 0, 1);
        if (atOnce || Ui.ReducesMotion) { BeginAnimation(ValueProperty, null); SetValue(ValueProperty, v); }
        else BeginAnimation(ValueProperty, new DoubleAnimation(v, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() });
    }

    protected override void OnRender(DrawingContext d)
    {
        double r = (Math.Min(ActualWidth, ActualHeight) - Line) / 2, v = (double)GetValue(ValueProperty);
        if (r <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        d.DrawEllipse(null, new Pen(Palette.Fade(Color, 0.2), Line), c, r, r);
        var pen = new Pen(Color, Line) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (v >= 0.999) { d.DrawEllipse(null, pen, c, r, r); return; }
        if (v <= 0.001) return;
        var a = v * 2 * Math.PI;
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(new(c.X, c.Y - r), false, false);
            s.ArcTo(new(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new(r, r), 0, v > 0.5, SweepDirection.Clockwise, true, false);
        }
        d.DrawGeometry(null, pen, g);
    }
}

/// <summary>A thin slider, 0 to 1 from left to right.</summary>
public sealed class Slide : FrameworkElement
{
    public double Value;
    public Brush Color = Brushes.White, Track = Brushes.Gray;
    public Action<double> Set = _ => { };
    public Func<double> Get = () => 0;

    protected override void OnRender(DrawingContext d)
    {
        double y = ActualHeight / 2, w = ActualWidth, x = 6 + (w - 12) * Math.Clamp(Value, 0, 1);
        d.DrawRectangle(Palette.Clear, null, new(0, 0, w, ActualHeight));
        d.DrawRoundedRectangle(Track, null, new(0, y - 2, w, 4), 2, 2);
        d.DrawRoundedRectangle(Color, null, new(0, y - 2, x, 4), 2, 2);
        d.DrawEllipse(Color, null, new(x, y), 6, 6);
    }
    private void Drag(MouseEventArgs e) => Set(Math.Clamp((e.GetPosition(this).X - 6) / Math.Max(1, ActualWidth - 12), 0, 1));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Drag(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Drag(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Set(Math.Clamp(Get() + (e.Delta > 0 ? 0.05 : -0.05), 0, 1)); e.Handled = true; }
}

/// <summary>Four bars that move while something plays.</summary>
public sealed class Equalizer : FrameworkElement
{
    private static readonly double[] Still = [0.45, 0.9, 0.6, 0.35], Speed = [1.1, 0.95, 1.25, 1.05];
    public static readonly DependencyProperty TimeProperty = DependencyProperty.Register("Time", typeof(double), typeof(Equalizer), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    private Brush color = Brushes.White;
    private bool moving;

    public Equalizer() { Width = 17; Height = 14; FlowDirection = FlowDirection.LeftToRight; }

    public void Update(Brush c, bool moves)
    {
        color = c;
        InvalidateVisual();
        moves &= !Ui.ReducesMotion;
        if (moves == moving) return;
        moving = moves;
        var a = new DoubleAnimation(0, 3600, TimeSpan.FromHours(1)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(a, 20);
        BeginAnimation(TimeProperty, moving ? a : null);
    }

    protected override void OnRender(DrawingContext d)
    {
        var t = (double)GetValue(TimeProperty);
        for (var i = 0; i < 4; i++)
        {
            var h = 14 * (moving ? 0.65 + 0.35 * Math.Sin(2 * Math.PI * t / Speed[i] + i * 1.9) : Still[i]);
            d.DrawRoundedRectangle(color, null, new(i * 4.6, 14 - h, 2.8, h), 1.4, 1.4);
        }
    }
}
