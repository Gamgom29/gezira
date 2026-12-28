using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gezira;

public enum Look { Sky, Black, White, Glass }
public enum ClockStyle { Digits, Stacked, Analog, Minimal, Numbered, Ring, Spoken, Flip, BigDate, Hijri, Terminal }
public enum ClockFont { Standard, Rounded, Serif, Mono }
public enum ChartStyle { Line, Rings, Bars }
public enum HomeWidget { Habits, Tasks, Worship, Clock, Music, Reading }
public enum Motion { Bounce, Pulse, Shake, Heartbeat }

public static class Names
{
    public static string Name(this Look l) => l switch { Look.Sky => "السما", Look.Black => "أسود", Look.White => "أبيض", _ => "شفاف" };
    public static string Name(this ClockStyle s) => s switch
    {
        ClockStyle.Digits => "أرقام", ClockStyle.Stacked => "فوق بعض", ClockStyle.Analog => "عقارب", ClockStyle.Minimal => "عقارب بسيطة", ClockStyle.Numbered => "عقارب بأرقام",
        ClockStyle.Ring => "حلقة", ClockStyle.Spoken => "بالكلام", ClockStyle.Flip => "قلّاب", ClockStyle.BigDate => "التاريخ كبير", ClockStyle.Hijri => "هجري", _ => "تيرمنال",
    };
    public static string Name(this ClockFont f) => f switch { ClockFont.Standard => "عادي", ClockFont.Rounded => "مدوّر", ClockFont.Serif => "كلاسيك", _ => "ثابت" };
    public static string Name(this ChartStyle s) => s switch { ChartStyle.Line => "خط بياني", ChartStyle.Rings => "دواير", _ => "عواميد" };
    public static string Name(this HomeWidget w) => w switch
    {
        HomeWidget.Habits => "العادات", HomeWidget.Tasks => "التاسكس", HomeWidget.Worship => "الصلاة الجاية", HomeWidget.Clock => "الساعة", HomeWidget.Music => "الأغنية", _ => "آية وحديث وأذكار",
    };
    public static string Name(this Motion m) => m switch { Motion.Bounce => "نط", Motion.Pulse => "نبض", Motion.Shake => "هزة", _ => "دقة قلب" };
}

public sealed record Companion
{
    public bool IsEnabled { get; set; } = true;
    public string Symbol { get; set; } = "moon.stars.fill";
    public uint Color { get; set; } = 0xFFD466;
    public Motion Motion { get; set; } = Motion.Bounce;
    public int Minutes { get; set; } = 30;

    public static readonly string[] Symbols = ["moon.stars.fill", "sparkles", "heart.fill", "star.fill", "leaf.fill", "flame.fill", "drop.fill", "sun.max.fill",
        "cloud.fill", "bolt.fill", "pawprint.fill", "cat.fill", "dog.fill", "bird.fill", "fish.fill", "tortoise.fill",
        "hare.fill", "ladybug.fill", "face.smiling", "hands.clap.fill", "cup.and.saucer.fill", "book.fill", "crown.fill", "balloon.fill"];
    public static readonly string[] Phrases = ["سبحان الله وبحمده", "صلِّ على النبي ﷺ", "أستغفر الله العظيم", "لا إله إلا الله وحده", "الحمد لله على كل حال",
        "لا حول ولا قوة إلا بالله", "اللهم صلِّ وسلم على نبينا محمد ﷺ", "سبحان الله العظيم", "حسبي الله ونعم الوكيل"];
}

/// <summary>A calendar on the web or in a file. Its address is often a secret, so it is kept encrypted for this Windows user.</summary>
public sealed record CalendarLink
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Secret { get; set; } = "";
    public uint Color { get; set; } = 0x3E8BFF;

    [JsonIgnore]
    public string Address
    {
        get { try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Secret), null, DataProtectionScope.CurrentUser)); } catch (Exception e) when (e is CryptographicException or FormatException) { return ""; } }
        set => Secret = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    }
}

public sealed record Preferences
{
    public string CityId { get; set; } = "cairo";
    public Look Look { get; set; } = Look.Sky;
    /// <summary>The line of sky under the island.</summary>
    public bool Horizon { get; set; } = true;
    /// <summary>Closed and with nothing to show, only a thin edge stays, so that it covers no title bar.</summary>
    public bool Slim { get; set; }
    /// <summary>Closed, it draws back to a line while a window is under it, because browsers have their tabs there.</summary>
    public bool Tucks { get; set; } = true;
    /// <summary>The next prayer inside the closed island when nothing else is there.</summary>
    public bool ShowsNext { get; set; } = true;
    public ClockStyle ClockStyle { get; set; }
    public ClockFont ClockFont { get; set; }
    /// <summary>0 follows the colour of the sky.</summary>
    public uint ClockColor { get; set; }
    public ChartStyle ChartStyle { get; set; }
    public HashSet<HomeWidget> HiddenWidgets { get; set; } = [];
    /// <summary>Ramadan comes and goes by itself with the Hijri date.</summary>
    public bool Ramadan { get; set; } = true;
    /// <summary>Days the local sighting of the moon is after the Umm al-Qura calendar.</summary>
    public int HijriShift { get; set; }
    public Shortcut Shortcut { get; set; } = new();
    public List<CalendarLink> Calendars { get; set; } = [];
    /// <summary>AI apps on this computer may use the island.</summary>
    public bool Mcp { get; set; }
    public bool PrayerAlerts { get; set; } = true;
    public bool TaskAlerts { get; set; } = true;
    public bool EventAlerts { get; set; } = true;
    public bool BatteryAlerts { get; set; } = true;
    public bool HeadphoneAlerts { get; set; } = true;
    public bool DownloadAlerts { get; set; }
    public bool KeepsClipboard { get; set; } = true;
    public bool CleansLinks { get; set; } = true;
    public Companion Companion { get; set; } = new();
    public FocusConfig Focus { get; set; } = new();
    public List<YouTubeChannel> Channels { get; set; } = YouTubeChannel.Defaults();
    public int Station { get; set; }
    public double RadioVolume { get; set; } = 0.7;
    public double YoutubeWidth { get; set; } = 1040;
    public double YoutubeHeight { get; set; } = 520;
    public List<string> Files { get; set; } = [];
    public string Greeted { get; set; } = "";
    /// <summary>The first run opens the settings once, since the app has no window of its own.</summary>
    public bool HasStarted { get; set; }
}

/// <summary>A key with its modifiers, as RegisterHotKey counts them.</summary>
public sealed record Shortcut
{
    public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;
    public bool IsEnabled { get; set; } = true;
    public uint Key { get; set; } = 'G';
    public uint Modifiers { get; set; } = Ctrl | Alt;

    [JsonIgnore]
    public string Name => ((Modifiers & Ctrl) != 0 ? "Ctrl + " : "") + ((Modifiers & Win) != 0 ? "Win + " : "") + ((Modifiers & Alt) != 0 ? "Alt + " : "") + ((Modifiers & Shift) != 0 ? "Shift + " : "")
        + (Key is >= '0' and <= '9' or >= 'A' and <= 'Z' ? ((char)Key).ToString() : System.Windows.Input.KeyInterop.KeyFromVirtualKey((int)Key).ToString());
}

/// <summary>Loads and saves one value as JSON in the app's folder.</summary>
public sealed class JsonFile<T>(string path) where T : class, new()
{
    public T Load()
    {
        string text;
        try { text = File.ReadAllText(path); } catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return new(); }
        try { return JsonSerializer.Deserialize<T>(text, Json.Options) ?? new(); }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            // Never overwrite the user's history because it could not be read.
            File.Move(path, Path.ChangeExtension(path, $"unreadable-{DateTimeOffset.Now.ToUnixTimeSeconds()}.json"), true);
            return new();
        }
    }

    /// <summary>Written beside the old file and then put in its place, so a crash in between loses nothing.</summary>
    public void Save(T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".new";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, Json.Options));
            File.Move(temp, path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write($"saving {Path.GetFileName(path)} failed: {e.Message}"); }
    }
}

public static class Log
{
    /// <summary>GEZIRA_NAME keeps a trial apart from the real app: its data, its single copy and starting with Windows.</summary>
    public static readonly string Name = Environment.GetEnvironmentVariable("GEZIRA_NAME") is { Length: > 0 } n ? n : "Gezira";
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);
    /// <summary>Problems only, and never what the user wrote or copied.</summary>
    public static void Write(string line)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var file = new FileInfo(Path.Combine(Folder, "log.txt"));
            if (file is { Exists: true, Length: > 200_000 }) file.Delete();
            File.AppendAllText(file.FullName, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
