namespace Gezira;

/// <summary>Home shows the newest videos from each channel's public feed. Playing and searching open YouTube itself in a web view.</summary>
public sealed class YouTubeService
{
    public sealed record Item(string Topic, YouTubeVideo Video);
    public IReadOnlyList<Item> Videos { get; private set; } = [];
    public bool IsLoading { get; private set; }
    public bool LoadFailed { get; private set; }
    public bool IsBrowsing { get; private set; }
    public bool CanGoBack { get; set; }
    public string? Topic { get; set; }
    public string? Address { get; private set; }
    public Action Changed = () => { };
    /// <summary>The web view, which lives in a window of its own over the page.</summary>
    public Action<string> Go = _ => { };
    public Action Back = () => { };
    public Func<string?> Here = () => null;

    private readonly Dictionary<string, ImageSource?> pictures = [];
    private DateTime loadedAt;
    private string loaded = "";
    private bool isPreview;

    public async void LoadHome(IReadOnlyList<YouTubeChannel> channels, bool force = false)
    {
        var key = string.Join(' ', channels.Select(c => c.Id + c.Topic));
        if (isPreview || IsLoading || !force && key == loaded && DateTime.Now - loadedAt < TimeSpan.FromMinutes(30)) return;
        IsLoading = true;
        Changed();
        var found = (await Task.WhenAll(channels.Select(async c =>
        {
            // The feed server refuses a request now and then, so try twice.
            for (var i = 0; i < 2; i++)
            {
                if (await Web.Text(c.Feed()) is { } text) return YouTube.ParseFeed(text).Select(v => new Item(c.Topic, v));
                await Task.Delay(1000);
            }
            return [];
        }))).SelectMany(x => x).OrderByDescending(x => x.Video.Published).ToList();
        IsLoading = false;
        LoadFailed = found.Count == 0 && channels.Count > 0;
        if (!LoadFailed) { Videos = found; loaded = key; loadedAt = DateTime.Now; }
        Changed();
    }

    /// <summary>A video's picture, or null until it has arrived.</summary>
    public ImageSource? Picture(YouTubeVideo v)
    {
        if (pictures.TryGetValue(v.Id, out var p)) return p;
        pictures[v.Id] = null;
        Fetch();
        return null;
        async void Fetch() { if (!isPreview && await Web.Image(v.Thumbnail) is { } i) { pictures[v.Id] = i; Changed(); } }
    }

    public void Open(string url) { IsBrowsing = true; Address = url; Go(url); Changed(); }
    public void Submit(string text) { if (YouTube.Destination(text) is { } u) Open(u.AbsoluteUri); }
    public void GoHome() { IsBrowsing = false; Address = null; Go("about:blank"); Changed(); }
    public void OpenInBrowser() => Web.Open(IsBrowsing && Here() is { } u && Uri.TryCreate(u, UriKind.Absolute, out var x) && YouTube.IsYouTube(x) ? u : "https://www.youtube.com");

    /// <summary>Finds the channel behind a link, a @handle or an id.</summary>
    public static async Task<YouTubeChannel?> Resolve(string input, string topic)
    {
        var t = input.Trim();
        var id = YouTube.ChannelId("youtube.com/channel/" + t) ?? YouTube.ChannelId(t);
        if (id is null)
        {
            var link = t.StartsWith('@') ? "https://www.youtube.com/" + t : t.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? t : "https://" + t;
            if (!Uri.TryCreate(link, UriKind.Absolute, out var u) || !YouTube.IsYouTube(u) || await Web.Text(u.AbsoluteUri) is not { } page) return null;
            id = YouTube.ChannelId(page);
        }
        if (id is null) return null;
        var c = new YouTubeChannel { Id = id, Name = t, Topic = topic };
        return await Web.Text(c.Feed()) is { } feed && YouTube.ParseFeed(feed) is [var first, ..] ? c with { Name = first.Channel } : null;
    }

    /// <summary>Sign-in and YouTube stay here; every other link goes to the user's browser.</summary>
    public static bool StaysInside(string url) => !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Host.Length == 0 || YouTube.IsYouTube(u)
        || u.Scheme == "https" && u.Host is "accounts.google.com" or "consent.google.com" or "accounts.youtube.com";

    public void SetPreview(IReadOnlyList<Item> v) { Videos = v; isPreview = true; }
}
