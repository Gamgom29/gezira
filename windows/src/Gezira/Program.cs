using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Gezira;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--mcp")) return Bridge.RunHelper();
        if (Environment.GetEnvironmentVariable("GEZIRA_SNAPSHOT") is { Length: > 0 } folder) return Snapshot.Run(folder);

        if (Environment.GetEnvironmentVariable("GEZIRA_BENCH") is { Length: > 0 } file) return Bench.Run(file);

        // A second copy would draw a second island on top of the first. It asks the first for its settings instead.
        using var one = new Mutex(true, $@"Local\{Log.Name}.One", out var isFirst);
        using var knock = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{Log.Name}.Settings");
        if (!isFirst) { knock.Set(); return 0; }
        // The installer sets it before it replaces the files.
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{Log.Name}.Quit");

        var app = NewApp();
        var model = new AppModel(DateTimeOffset.Now, true);
        var island = new IslandWindow(model);
        SettingsWindow? settings = null;
        void Settings(SettingsPage page)
        {
            island.CloseIsland();
            if (settings is null) { settings = new(model); settings.Closed += (_, _) => settings = null; settings.Show(page); }
            else settings.Show(page);
        }
        model.OpenSettings = Settings;
        island.Show();
        model.Start();
        using var tray = Tray(model, island, Settings);
        ThreadPool.RegisterWaitForSingleObject(knock, (_, _) => app.Dispatcher.BeginInvoke(() => Settings(SettingsPage.General)), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(() => app.Shutdown()), null, -1, true);
        app.SessionEnding += (_, _) => model.SaveNow();
        app.Exit += (_, _) => model.Stop();
        if (!model.Prefs.HasStarted && !args.Contains("--quiet")) { model.Set(p => p.HasStarted = true); Settings(SettingsPage.General); }
        return app.Run();
    }

    public static Application NewApp()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // Else what is started before the message loop would come back on another thread.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(DependencyObject), new FrameworkPropertyMetadata(600));
        // One failed action must not take the island, and what was not saved yet, down with it.
        app.DispatcherUnhandledException += (_, e) => { Log.Write(e.Exception.ToString()); e.Handled = true; };
        return app;
    }

    private static Forms.NotifyIcon Tray(AppModel m, IslandWindow island, Action<SettingsPage> settings)
    {
        using var stream = Application.GetResourceStream(new("pack://application:,,,/Assets/Gezira.ico"))!.Stream;
        var menu = new Forms.ContextMenuStrip { RightToLeft = Forms.RightToLeft.Yes, ShowImageMargin = false };
        void Item(string text, Action act) => menu.Items.Add(text, null, (_, _) => Application.Current.Dispatcher.BeginInvoke(act));
        Item("افتح الجزيرة", island.ToggleFromKeyboard);
        Item("الإعدادات", () => settings(SettingsPage.General));
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("اقفل جزيرة", () => Application.Current.Shutdown());
        var tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize), Text = "جزيرة", ContextMenuStrip = menu, Visible = true };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Application.Current.Dispatcher.BeginInvoke(island.ToggleFromKeyboard); };
        return tray;
    }
}
