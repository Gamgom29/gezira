namespace Gezira;

/// <summary>Reads calendars from the links and files the user adds (Google, Outlook and iCloud all give one). Read only.</summary>
public sealed class CalendarService
{
    public sealed record Event(CalendarEvent Info, uint Color)
    {
        public string Title => string.IsNullOrWhiteSpace(Info.Title) ? "من غير اسم" : Info.Title;
        public DateTimeOffset Start => Info.Start;
        public DateTimeOffset End => Info.End;
    }

    public Dictionary<string, List<Event>> Events { get; private set; } = [];
    public List<Event> Upcoming { get; private set; } = [];
    public bool HasLinks { get; private set; }
    /// <summary>The calendars that could not be read at the last try.</summary>
    public HashSet<Guid> Failed { get; } = [];
    public Action Changed = () => { };

    private readonly Dictionary<Guid, (uint Color, string Text)> texts = [];
    private DateTime month = DateTime.Today;
    private DateTimeOffset fetched, upcomingRead;
    private bool isPreview, isLoading;

    /// <summary>Asks the web at most every ten minutes unless `force`.</summary>
    public async void Load(IReadOnlyList<CalendarLink> links, bool force = false)
    {
        if (isPreview) return;
        HasLinks = links.Count > 0;
        foreach (var gone in texts.Keys.Except(links.Select(l => l.Id)).ToList()) texts.Remove(gone);
        if (isLoading || !force && DateTimeOffset.Now - fetched < TimeSpan.FromMinutes(10)) return;
        isLoading = true;
        fetched = DateTimeOffset.Now;
        try
        {
            foreach (var l in links.ToList())
            {
                var text = await Read(l.Address);
                if (text is null) { Failed.Add(l.Id); continue; }
                Failed.Remove(l.Id);
                texts[l.Id] = (l.Color, text);
            }
        }
        finally { isLoading = false; }
        upcomingRead = default;
        Show(month);
    }

    public static async Task<string?> Read(string address)
    {
        string? text;
        if (address.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) address = "https://" + address[9..];
        if (Uri.TryCreate(address, UriKind.Absolute, out var u) && u.Scheme == "https") text = await Web.Text(address);
        else
        {
            try { text = File.Exists(address) ? await File.ReadAllTextAsync(address) : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { text = null; }
        }
        return text is not null && Ics.IsCalendar(text) ? text : null;
    }

    public void Show(DateTime date)
    {
        month = date;
        if (isPreview) return;
        var from = new DateTime(date.Year, date.Month, 1);
        var to = from.AddMonths(1);
        var days = new Dictionary<string, List<Event>>();
        foreach (var e in Between(new(from), new(to)))
        {
            // An event that spans days shows on each of them.
            var d = e.Start.LocalDateTime < from ? from : e.Start.LocalDateTime.Date;
            do { (days.TryGetValue(DayKey.Of(d), out var list) ? list : days[DayKey.Of(d)] = []).Add(e); d = d.AddDays(1); }
            while (d < e.End.LocalDateTime && d < to);
        }
        Events = days;
        Changed();
    }

    /// <summary>Timed events starting within the next day, read again every five minutes.</summary>
    public void RefreshUpcoming(DateTimeOffset now)
    {
        if (isPreview || texts.Count == 0 || now - upcomingRead < TimeSpan.FromMinutes(5)) return;
        upcomingRead = now;
        Upcoming = [.. Between(now, now.AddDays(1)).Where(e => !e.Info.IsAllDay && e.Start > now)];
    }

    /// <summary>When the day is taken, without what for; null without calendars.</summary>
    public List<(DateTimeOffset Start, DateTimeOffset End)>? Busy(string day)
    {
        if (texts.Count == 0 || DayKey.Date(day) is not { } noon) return null;
        DateTimeOffset from = new(noon.Date), to = new(noon.Date.AddDays(1));
        return [.. Between(from, to).Where(e => !e.Info.IsAllDay).Select(e => (e.Start > from ? e.Start : from, e.End < to ? e.End : to))];
    }

    private IEnumerable<Event> Between(DateTimeOffset from, DateTimeOffset to) =>
        texts.Values.SelectMany(t => Ics.Read(t.Text, from, to).Select(e => new Event(e, t.Color))).OrderBy(e => !e.Info.IsAllDay).ThenBy(e => e.Start);

    public void SetPreview(Dictionary<string, List<Event>> days, List<Event> upcoming) { isPreview = true; HasLinks = true; Events = days; Upcoming = upcoming; }
}
