using System.Text.Json;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace Gezira;

/// <summary>Reads and controls whatever plays on this computer: Spotify, a browser, any player that shows in Windows' own media controls.</summary>
public sealed class MusicService
{
    public sealed record Track(string Player, string Title, string Artist, double Duration, double Position, bool IsPlaying, DateTimeOffset Updated, bool CanSeek = true)
    {
        public double At(DateTimeOffset now)
        {
            var p = IsPlaying ? Position + (now - Updated).TotalSeconds : Position;
            return Duration > 0 ? Math.Clamp(p, 0, Duration) : Math.Max(0, p);
        }
        public string Id => $"{Player}\n{Title}\n{Artist}";
    }
    public sealed record Source(string Id, string Name, string Title, bool IsPlaying);

    public Track? Current { get; private set; }
    public ImageSource? Artwork { get; private set; }
    public List<LyricLine> Lyrics { get; private set; } = [];
    /// <summary>Everything that shows in Windows' media controls now.</summary>
    public IReadOnlyList<Source> Sources { get; private set; } = [];
    public bool IsPlaying => Current?.IsPlaying ?? false;
    public double Volume { get; private set; } = 0.5;

    public Action OnPlaying = () => { };
    public Action Changed = () => { };
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private readonly List<Session> watched = [];
    private Session? session;
    private string? chosen;
    private int turn;
    private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;

    public async void Start()
    {
        try
        {
            manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            manager.SessionsChanged += (_, _) => Refresh();
            manager.CurrentSessionChanged += (_, _) => Refresh();
            Refresh();
        }
        catch (Exception e) { Log.Write($"media controls: {e.Message}"); }
    }

    /// <summary>Players report several times per change, so only the last report within a moment is read.</summary>
    public void Refresh() => ui.BeginInvoke(async () =>
    {
        var mine = ++turn;
        await Task.Delay(120);
        if (mine != turn || manager is null) return;
        try { await Read(mine); } catch (Exception e) { Log.Write($"reading the player: {e.Message}"); }
    });

    public void ReadVolume() { var v = Audio.Volume; if (Math.Abs(v - Volume) > 0.004) { Volume = v; Changed(); } }

    private async Task Read(int mine)
    {
        var all = manager!.GetSessions().ToList();
        foreach (var s in all.Where(s => !watched.Any(w => ReferenceEquals(w, s) || w.SourceAppUserModelId == s.SourceAppUserModelId)))
        {
            watched.Add(s);
            s.MediaPropertiesChanged += (_, _) => Refresh();
            s.PlaybackInfoChanged += (_, _) => Refresh();
            s.TimelinePropertiesChanged += (_, _) => Refresh();
        }
        watched.RemoveAll(w => all.All(s => s.SourceAppUserModelId != w.SourceAppUserModelId));

        var found = new List<(Session Session, Track Track, GlobalSystemMediaTransportControlsSessionMediaProperties Info)>();
        foreach (var s in all)
        {
            var info = await s.TryGetMediaPropertiesAsync();
            if (mine != turn) return;
            if (info is null || string.IsNullOrWhiteSpace(info.Title)) continue;
            var time = s.GetTimelineProperties();
            var play = s.GetPlaybackInfo();
            // A player that never says when it read the position reports the year 1601.
            var updated = time.LastUpdatedTime.Year > 2000 ? time.LastUpdatedTime : DateTimeOffset.Now;
            found.Add((s, new(s.SourceAppUserModelId, info.Title, string.IsNullOrWhiteSpace(info.Artist) ? info.AlbumArtist : info.Artist, (time.EndTime - time.StartTime).TotalSeconds,
                (time.Position - time.StartTime).TotalSeconds, play.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, updated, play.Controls.IsPlaybackPositionEnabled), info));
        }
        var first = manager.GetCurrentSession()?.SourceAppUserModelId;
        var now = found.OrderByDescending(f => f.Track.IsPlaying).ThenByDescending(f => f.Track.Player == chosen).ThenByDescending(f => f.Track.Player == Current?.Player).ThenByDescending(f => f.Track.Player == first).FirstOrDefault();
        if (chosen is not null && found.FirstOrDefault(f => f.Track.Player == chosen) is { Session: not null } c) now = c;
        var changed = now.Track?.Id != Current?.Id;
        if (now.Track?.IsPlaying == true && !IsPlaying) OnPlaying();
        session = now.Session;
        Current = now.Track;
        Sources = [.. found.Select(f => new Source(f.Track.Player, Name(f.Track.Player), f.Track.Title, f.Track.IsPlaying))];
        Volume = Audio.Volume;
        if (changed) { Artwork = null; Lyrics = []; }
        Changed();
        if (now.Track is not { } t) return;
        if (changed) LoadLyrics(t);
        if (Artwork is null && now.Info.Thumbnail is { } thumbnail)
        {
            using var stream = await thumbnail.OpenReadAsync();
            using var copy = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(copy);
            if (Current?.Id == t.Id) { Artwork = Web.Image(copy.ToArray(), 320); Changed(); }
        }
    }

    /// <summary>"Spotify" from "Spotify.exe" or "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify".</summary>
    internal static string Name(string id)
    {
        var s = id.Split('!')[^1];
        if (s.Equals("App", StringComparison.OrdinalIgnoreCase)) s = id.Split('_')[0].Split('.')[^1];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = Path.GetFileNameWithoutExtension(s);
        s = s.Split('.')[0];
        return s.ToLowerInvariant() switch { "msedge" => "Edge", "" => id, "zunemusic" or "microsoft" => "Media Player", _ => char.ToUpperInvariant(s[0]) + s[1..] };
    }

    public void Choose(string player) { chosen = player; Refresh(); }
    public void PlayPause() => Command(s => s.TryTogglePlayPauseAsync());
    public void Pause() => Command(s => s.TryPauseAsync());
    public void Next() => Command(s => s.TrySkipNextAsync());
    public void Previous() => Command(s => s.TrySkipPreviousAsync());

    public void Seek(double seconds)
    {
        if (Current is null) return;
        Current = Current with { Position = seconds, Updated = DateTimeOffset.Now };
        Command(s => s.TryChangePlaybackPositionAsync((long)(seconds * TimeSpan.TicksPerSecond)));
    }
    public void SetVolume(double v) { Volume = v; Audio.Volume = v; }

    private async void Command(Func<Session, Windows.Foundation.IAsyncOperation<bool>> act)
    {
        if (session is not { } s) return;
        try { await act(s); } catch (Exception e) { Log.Write($"player command: {e.Message}"); }
        Refresh();
    }

    /// <summary>Synced lyrics come from lrclib.net, a free public database, by title and artist.</summary>
    private async void LoadLyrics(Track t)
    {
        if (t.Artist.Length == 0 || t.Duration < 30) return;
        var text = await Web.Text($"https://lrclib.net/api/get?track_name={Uri.EscapeDataString(t.Title)}&artist_name={Uri.EscapeDataString(t.Artist)}&duration={(int)t.Duration}");
        if (text is null || Current?.Id != t.Id) return;
        try
        {
            using var j = JsonDocument.Parse(text);
            if (j.RootElement.TryGetProperty("syncedLyrics", out var l) && l.GetString() is { } lrc) { Lyrics = Core.Lyrics.Parse(lrc); Changed(); }
        }
        catch (JsonException) { }
    }

    public void SetPreview(Track t, List<LyricLine> lyrics, List<Source> sources) { Current = t; Lyrics = lyrics; Sources = sources; }
}
