using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace Gezira.Setup;

/// <summary>Something the user can put right; the message is for them.</summary>
public sealed class SetupFailure(string message) : Exception(message);

/// <summary>Puts the app on this computer for this user, and takes it away again.</summary>
public static class Installation
{
    /// <summary>GEZIRA_NAME keeps a trial apart from the real app, here and in the app itself.</summary>
    public static readonly string Name = Environment.GetEnvironmentVariable("GEZIRA_NAME") is { Length: > 0 } n ? n : "Gezira";
    private static string In(Environment.SpecialFolder f, params string[] rest) => Path.Combine([Environment.GetFolderPath(f), .. rest]);
    public static string Folder => In(Environment.SpecialFolder.LocalApplicationData, "Programs", Name);
    public static string App => Path.Combine(Folder, "Gezira.exe");
    private static string Shortcut => In(Environment.SpecialFolder.Programs, (Name == "Gezira" ? "جزيرة (Gezira)" : Name) + ".lnk");
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static string RemoveKey => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;

    private static Stream Payload => Assembly.GetExecutingAssembly().GetManifestResourceStream("payload");
    public static bool HasPayload => Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains("payload");

    private static bool IsOpen
    {
        get { if (!Mutex.TryOpenExisting(@"Local\" + Name + ".One", out var one)) return false; one.Dispose(); return true; }
    }

    /// <summary>Asks the app to quit, which saves first. What is left in the folder, such as the helper of an AI app, is ended because it holds the files.</summary>
    private static void QuitApp()
    {
        if (EventWaitHandle.TryOpenExisting(@"Local\" + Name + ".Quit", out var quit)) using (quit) quit.Set();
        for (var i = 0; i < 60 && IsOpen; i++) Thread.Sleep(100);
        foreach (var p in Process.GetProcessesByName("Gezira"))
            using (p)
                try { if (p.MainModule.FileName.StartsWith(Folder + @"\", StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        if (IsOpen) throw new SetupFailure("جزيرة مفتوحة من مكان تاني. اقفلها من الأيقونة اللي جنب الساعة، وجرّب تاني.");
    }

    public static void Install(Action<double> progress)
    {
        if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version < new Version(10, 0, 19041)) throw new SetupFailure("جزيرة محتاجة ويندوز 10 إصدار 2004 أو أحدث، 64 بت.");
        string fresh = Folder + ".new", old = Folder + ".old";
        try
        {
            Clear(fresh); Clear(old);
            using (var zip = new ZipArchive(Payload))
            {
                long all = Math.Max(1, zip.Entries.Sum(e => e.Length)), done = 0;
                foreach (var e in zip.Entries)
                {
                    // Everything is in one folder inside the zip.
                    var name = e.FullName.Substring(e.FullName.IndexOf('/') + 1);
                    if (name.Length == 0 || name.EndsWith("/")) continue;
                    var to = Path.Combine(fresh, name.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var from = e.Open()) using (var file = File.Create(to)) from.CopyTo(file);
                    done += e.Length;
                    progress((double)done / all);
                }
            }
            if (!File.Exists(Path.Combine(fresh, "Gezira.exe"))) throw new SetupFailure("ملف التسطيب ناقص. نزّله تاني.");
            QuitApp();
            // The old one stays until the new one is in its place.
            if (Directory.Exists(Folder)) Move(Folder, old);
            try { Move(fresh, Folder); }
            catch { if (Directory.Exists(old) && !Directory.Exists(Folder)) Directory.Move(old, Folder); throw; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new SetupFailure("ما قدرتش أكتب الملفات. اتأكد إن فيه حوالي نص جيجا فاضية، وجرّب تاني.\n" + e.Message); }
        try { Clear(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Register();
    }

    /// <summary>A virus scanner may still be reading files that were just written.</summary>
    private static void Move(string from, string to)
    {
        for (var i = 0; ; i++)
            try { Directory.Move(from, to); return; }
            catch (Exception e) when (i < 20 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(500); }
    }

    private static void Clear(string folder) { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    private static void Register()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        Directory.CreateDirectory(Path.GetDirectoryName(Shortcut));
        // This old interface cannot write a name in Arabic, so the file gets its name afterwards.
        var plain = Path.Combine(Path.GetTempPath(), "Gezira-" + Guid.NewGuid().ToString("N") + ".lnk");
        dynamic link = shell.CreateShortcut(plain);
        link.TargetPath = App;
        link.WorkingDirectory = Folder;
        link.Description = "Gezira";
        link.Save();
        File.Copy(plain, Shortcut, true);
        File.Delete(plain);

        using (var k = Registry.CurrentUser.CreateSubKey(RemoveKey))
        {
            k.SetValue("DisplayName", Name == "Gezira" ? "Gezira · جزيرة" : Name);
            k.SetValue("DisplayIcon", App);
            k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
            k.SetValue("Publisher", "Gezira");
            k.SetValue("InstallLocation", Folder);
            k.SetValue("UninstallString", $"\"{Path.Combine(Folder, "Uninstall.exe")}\"");
            k.SetValue("URLInfoAbout", "https://github.com/Gamgom29/gezira");
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        // Whoever already starts it with Windows should get this copy.
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (run?.GetValue(Name) is not null) run.SetValue(Name, $"\"{App}\" --quiet");
    }

    public static void Open() => Process.Start(new ProcessStartInfo(App) { WorkingDirectory = Folder, UseShellExecute = false })?.Dispose();

    private static bool IsRegistered { get { using var k = Registry.CurrentUser.OpenSubKey(RemoveKey); return k?.GetValue("InstallLocation") as string == Folder; } }

    public static void Remove(bool withData)
    {
        try
        {
            QuitApp();
            // Only a folder this installer made, also when a removal stopped half way.
            if (Directory.Exists(Folder) && IsRegistered)
                for (var i = 0; ; i++)
                    try { Clear(Folder); break; }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (i == 10) throw; Thread.Sleep(500); }
            if (File.Exists(Shortcut)) File.Delete(Shortcut);
            using (var run = Registry.CurrentUser.OpenSubKey(RunKey, true)) run?.DeleteValue(Name, false);
            if (withData) { Clear(In(Environment.SpecialFolder.ApplicationData, Name)); Clear(In(Environment.SpecialFolder.LocalApplicationData, Name)); }
            Registry.CurrentUser.DeleteSubKeyTree(RemoveKey, false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new SetupFailure("ما قدرتش أشيل كل الملفات. جرّب تاني بعد شوية.\n" + e.Message); }
    }
}
