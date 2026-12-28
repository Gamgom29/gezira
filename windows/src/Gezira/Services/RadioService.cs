using MediaPlayer = Windows.Media.Playback.MediaPlayer;
using System.Windows.Threading;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Gezira;

/// <summary>Live internet streams of the stations.</summary>
public sealed record Station(int Id, string Name, string Country, string Url)
{
    public static readonly Station[] All =
    [
        new(0, "إذاعة القرآن الكريم من القاهرة", "مصر", "https://stream.radiojar.com/8s5u5tpdtwzuv"),
        new(1, "إذاعة القرآن الكريم من مكة", "السعودية", "https://stream.radiojar.com/0tpy1h0kxtzuv"),
        new(2, "إذاعة القرآن الكريم من الكويت", "الكويت", "https://radio.mp3islam.com/listen/quran_radio/radio.mp3"),
        new(3, "إذاعة القرآن الكريم من الجزائر", "الجزائر", "https://webradio1.tda.dz:8001/Coran_64K.mp3"),
        new(4, "إذاعة القرآن الكريم من الشارقة", "الإمارات", "https://l3.itworkscdn.net/smcquranlive/quranradiolive/icecast.audio"),
    ];
}

public enum RadioState { Stopped, Connecting, Playing, Failed }

public sealed class RadioService
{
    public RadioState State { get; private set; }
    public Station Station { get; private set; } = Station.All[0];
    public bool IsOn => State is RadioState.Playing or RadioState.Connecting;
    public Action WillPlay = () => { };
    public Action Changed = () => { };
    private double volume = 0.7;
    public double Volume { get => volume; set { volume = value; if (player is not null) player.Volume = value; } }

    private MediaPlayer? player;
    private bool retried;
    private readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer deadline = new() { Interval = TimeSpan.FromSeconds(9) };

    public RadioService() => deadline.Tick += (_, _) => GiveUp();

    public void Select(Station s, bool play) { Station = s; retried = false; if (play) Start(); else Stop(); }
    public void Toggle() { if (IsOn) Stop(); else { retried = false; Start(); } }
    public void Step(int by) { var n = Station.All.Length; Select(Station.All[(Station.Id + by + n) % n], IsOn); }
    public void Stop() { Drop(); State = RadioState.Stopped; Changed(); }

    private void Start()
    {
        Drop();
        WillPlay();
        State = RadioState.Connecting;
        var p = player = new MediaPlayer { Volume = volume, AudioCategory = MediaPlayerAudioCategory.Media, AutoPlay = true };
        // Else the station would show in Windows' media controls, and the music page would take it for a song.
        p.CommandManager.IsEnabled = false;
        p.PlaybackSession.PlaybackStateChanged += (s, _) =>
        {
            var plays = s.PlaybackState == MediaPlaybackState.Playing;
            ui.BeginInvoke(() =>
            {
                if (player != p || !IsOn) return;
                State = plays ? RadioState.Playing : RadioState.Connecting;
                deadline.Stop();
                if (plays) retried = false; else deadline.Start();
                Changed();
            });
        };
        p.MediaFailed += (_, _) => ui.BeginInvoke(() => { if (player == p) GiveUp(); });
        p.Source = MediaSource.CreateFromUri(new(Station.Url));
        deadline.Start();
        Changed();
    }

    /// <summary>A dead stream may never report an error; it just stays silent. Some stations answer only the second time.</summary>
    private void GiveUp()
    {
        if (State != RadioState.Connecting) return;
        if (!retried) { retried = true; Start(); return; }
        Drop();
        State = RadioState.Failed;
        Changed();
    }

    private void Drop()
    {
        deadline.Stop();
        var old = player;
        player = null;
        if (old is null) return;
        old.Pause();
        old.Source = null;
        old.Dispose();
    }

    public void SetPreview(RadioState s, Station station) { State = s; Station = station; }
}
