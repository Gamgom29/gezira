using System.Runtime.InteropServices;
using System.Text;

namespace Gezira;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct SYSTEM_POWER_STATUS { public byte Line, Flag, Percent, Saver; public uint Life, FullLife; }
    [StructLayout(LayoutKind.Sequential)] public struct MEMORYSTATUSEX { public uint Length, Load; public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, FreeExtended; }

    public const int WM_HOTKEY = 0x312, WM_MOUSEACTIVATE = 0x21, WM_CLIPBOARDUPDATE = 0x31D, WM_DISPLAYCHANGE = 0x7E, WM_DPICHANGED = 0x2E0;
    public const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TRANSPARENT = 0x20;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
    public static readonly nint Topmost = -1;

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern nint GetShellWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(nint m, ref MONITORINFO i);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLong(nint h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLong(nint h, int i, nint v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string? c, string? t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowEx(nint p, nint after, string? c, string? t);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint SendMessageTimeout(nint h, uint m, nint w, string? l, uint flags, uint ms, out nint r);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(nint h);
    [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(nint h);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(nint h);
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint h);
    [DllImport("gdi32.dll")] public static extern nint CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(nint h, nint rgn, bool redraw);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint h, int a, ref int v, int size);

    public static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    /// <summary>Any mouse button.</summary>
    public static bool ButtonDown => IsDown(1) || IsDown(2) || IsDown(4);
    [StructLayout(LayoutKind.Sequential)] private struct BLUR { public uint Flags; public int Enable; public nint Region; public int Maximized; }
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(nint h, ref BLUR b);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("user32.dll")] public static extern nint WindowFromPoint(POINT p);
    [DllImport("gdi32.dll")] private static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    private delegate nint Subclass(nint h, uint msg, nint w, nint l, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint h, Subclass f, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint h, uint msg, nint w, nint l);
    [StructLayout(LayoutKind.Sequential)] private struct STYLES { public uint Old, New; }
    // Kept, or it would be collected while Windows still calls it.
    private static readonly Subclass KeepsLayered = (h, msg, w, l, _, _) =>
    {
        var asked = msg == 0x7C && (int)w == GWL_EXSTYLE ? Marshal.PtrToStructure<STYLES>(l) : default;
        var r = DefSubclassProc(h, msg, w, l);
        if (msg == 0x7C && (int)w == GWL_EXSTYLE) Marshal.StructureToPtr(asked with { New = asked.New | 0x80000 }, l, false);
        return r;
    };

    /// <summary>Lets the desktop show through wherever the window draws nothing, while the graphics card draws straight to the screen.
    /// The layered style is only there because clicks do not pass through a window without it, and WPF would take it away.</summary>
    public static void MakeClear(nint h)
    {
        var none = CreateRectRgn(0, 0, -1, -1);
        var b = new BLUR { Flags = 3, Enable = 1, Region = none };
        _ = DwmEnableBlurBehindWindow(h, ref b);
        DeleteObject(none);
        SetWindowSubclass(h, KeepsLayered, 1, 0);
        SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | 0x80000);
        SetLayeredWindowAttributes(h, 0, 255, 2);
    }

    public static POINT Cursor { get { GetCursorPos(out var p); return p; } }

    public static MONITORINFO Monitor(nint m) { var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfo(m, ref i); return i; }

    public static string ClassName(nint h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }

    private delegate bool Each(nint h, nint l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Each f, nint l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint h);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint h, int a, out int v, int size);

    /// <summary>An app's window, other than `self`, reaches into the area. The desktop, the taskbar and overlays do not count.</summary>
    public static bool HasWindowIn(RECT area, nint self)
    {
        var found = false;
        EnumWindows((h, _) =>
        {
            if (h == self || !IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out var r)) return true;
            if (r.Left >= area.Right || r.Right <= area.Left || r.Top >= area.Bottom || r.Bottom <= area.Top) return true;
            if ((GetWindowLong(h, GWL_EXSTYLE) & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT)) != 0) return true;
            // Windows keeps closed Store apps and those of other desktops as cloaked windows.
            if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
            if (ClassName(h) is "WorkerW" or "Progman" or "XamlExplorerHostIslandWindow" or "ForegroundStaging" or "Windows.UI.Core.CoreWindow") return true;
            found = true;
            return false;
        }, 0);
        return found;
    }

    /// <summary>A game, a film or a presentation covers the display `m`.</summary>
    public static bool IsFullscreen(nint m)
    {
        var h = GetForegroundWindow();
        if (h == 0 || h == GetShellWindow() || MonitorFromWindow(h, 2) != m || ClassName(h) is "WorkerW" or "Progman" or "XamlExplorerHostIslandWindow" or "ForegroundStaging") return false;
        GetWindowThreadProcessId(h, out var pid);
        if (pid == Environment.ProcessId || !GetWindowRect(h, out var r)) return false;
        var f = Monitor(m).Monitor;
        return r.Left <= f.Left && r.Top <= f.Top && r.Right >= f.Right && r.Bottom >= f.Bottom;
    }

    public static void Press(params byte[] keys)
    {
        foreach (var k in keys) keybd_event(k, 0, 0, 0);
        foreach (var k in keys.Reverse()) keybd_event(k, 0, 2, 0);
    }
}
