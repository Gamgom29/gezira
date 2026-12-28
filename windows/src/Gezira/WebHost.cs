using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Gezira;

/// <summary>YouTube itself. A web view cannot be drawn inside a transparent window, so it has a window of its own that lies exactly over its place in the island. There is one, so a video survives switching pages.</summary>
public sealed class WebHost : Window
{

    private static WebHost? shared;

    private readonly AppModel m;
    private readonly WebView2 web = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(15, 15, 15) };
    private readonly DispatcherTimer appear = new() { Interval = TimeSpan.FromMilliseconds(520) };
    private FrameworkElement? place;
    private (int, int, int, int) placed;
    private string? wanted;
    private bool isReady;
    public string? Problem { get; private set; }

    /// <summary>The place in the island that the web page covers.</summary>
    public static UIElement Page(Ui u)
    {
        var box = new Border { Background = u.C.Card, CornerRadius = new(8), Child = u.Text(() => shared?.Problem ?? "بيفتح يوتيوب…", 13, 500, () => u.C.Ink2).Center() };
        box.Loaded += (_, _) =>
        {
            if (Window.GetWindow(box) is not IslandWindow island) return;
            shared ??= new(u.M, island);
            shared.Attach(box);
        };
        u.Done(() => shared?.Detach());
        return box;
    }

    private WebHost(AppModel model, Window island)
    {
        m = model;
        Owner = island;
        Title = "YouTube";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Palette.Hex(0x0F0F0F);
        WindowStartupLocation = WindowStartupLocation.Manual;
        (Left, Top, Width, Height) = (-9000, 0, 800, 400);
        Content = web;
        appear.Tick += (_, _) => { appear.Stop(); Lay(); };
        m.Youtube.Go = Go;
        m.Youtube.Back = () => { if (isReady && web.CoreWebView2.CanGoBack) web.CoreWebView2.GoBack(); };
        m.Youtube.Here = () => isReady ? web.CoreWebView2.Source : null;
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) { m.RequestClose(); e.Handled = true; } };
        var h = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLong(h, Native.GWL_EXSTYLE, Native.GetWindowLong(h, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW);
        var round = 2;
        _ = Native.DwmSetWindowAttribute(h, 33, ref round, 4);
        wanted = m.Youtube.Address;
        // Needs a visible window once; this one is far off the screen until its place is known.
        Show();
        Begin();
    }

    private async void Begin()
    {
        try
        {
            var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log.Name, "Web");
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, folder, new() { AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required" }));
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or COMException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Log.Write(e.ToString());
            Problem = "محتاج WebView2 من Microsoft عشان يفتح يوتيوب هنا. افتحه في المتصفح من فوق.";
            m.Notify();
            return;
        }
        var c = web.CoreWebView2;
        c.Settings.AreDevToolsEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.NavigationStarting += (_, e) => { if (e.Uri != "about:blank" && !YouTubeService.StaysInside(e.Uri)) { e.Cancel = true; if (e.IsUserInitiated) Web.Open(e.Uri); } };
        c.NewWindowRequested += (_, e) => { e.Handled = true; if (YouTubeService.StaysInside(e.Uri)) c.Navigate(e.Uri); else if (e.IsUserInitiated) Web.Open(e.Uri); };
        c.HistoryChanged += (_, _) => { m.Youtube.CanGoBack = c.CanGoBack; m.Notify(); };
        isReady = true;
        if (wanted is { } url) c.Navigate(url);
    }

    private void Go(string url) { wanted = url; if (isReady) web.CoreWebView2.Navigate(url); }

    /// <summary>A video keeps still while the island is closed, and goes on when it opens again.</summary>
    private void Run(string script) { if (isReady) _ = web.CoreWebView2.ExecuteScriptAsync(script); }

    private void Attach(FrameworkElement box)
    {
        Detach();
        place = box;
        box.LayoutUpdated += Follow;
        appear.Start();
    }

    private void Detach()
    {
        appear.Stop();
        if (place is null) return;
        place.LayoutUpdated -= Follow;
        place = null;
        placed = default;
        Hide();
        Run("(()=>{const v=document.querySelector('video');if(v&&!v.paused){v.pause();v.dataset.gezira=1}})()");
    }

    private void Follow(object? s, EventArgs e) { if (!appear.IsEnabled) Lay(); }

    private void Lay()
    {
        if (place is not { IsVisible: true, ActualWidth: > 10 } p || PresentationSource.FromVisual(p) is null) return;
        // The place is mirrored with the rest of the page.
        Point a = p.PointToScreen(default), b = p.PointToScreen(new(p.ActualWidth, p.ActualHeight));
        int x = (int)Math.Round(Math.Min(a.X, b.X)), y = (int)Math.Round(a.Y), w = (int)Math.Round(Math.Abs(b.X - a.X)), h = (int)Math.Round(b.Y - a.Y);
        if (placed == (x, y, w, h)) return;
        placed = (x, y, w, h);
        Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.Topmost, x, y, w, h, Native.SWP_NOACTIVATE);
        if (IsVisible) return;
        Show();
        Run("(()=>{const v=document.querySelector('video');if(v&&v.dataset.gezira){delete v.dataset.gezira;v.play()}})()");
    }
}
