namespace Gezira.Core;

/// <summary>Countdown based on an end date, so it stays right through sleep and missed ticks.</summary>
public sealed class Countdown(double duration = 25 * 60)
{
    private DateTimeOffset? end;
    private double? paused;

    public double Duration { get; private set; } = duration;
    public bool IsRunning => end is not null;
    public bool IsActive => end is not null || paused is not null;

    public double Remaining(DateTimeOffset now) => end is { } e ? Math.Max(0, (e - now).TotalSeconds) : paused ?? Duration;

    public void SetDuration(double seconds) { if (!IsActive) Duration = Math.Clamp(seconds, 60, 180 * 60); }

    /// <summary>Starts when idle, resumes when paused, pauses when running.</summary>
    public void Toggle(DateTimeOffset now)
    {
        var left = Remaining(now);
        if (IsRunning) { end = null; paused = left; } else { end = now.AddSeconds(left); paused = null; }
    }

    public void Stop() { end = null; paused = null; }

    /// <summary>True once, when the countdown reaches zero, and resets it.</summary>
    public bool FinishIfDue(DateTimeOffset now)
    {
        if (end is not { } e || now < e) return false;
        Stop();
        return true;
    }

    public static string Format(double seconds)
    {
        var s = (int)Math.Ceiling(seconds);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}

public sealed record FocusConfig
{
    public int Work { get; set; } = 25;
    public int ShortBreak { get; set; } = 5;
    public int LongBreak { get; set; } = 15;
    public int BeforeLong { get; set; } = 4;
    public int Total { get; set; } = 4;
    public int DailyGoal { get; set; } = 120;
}

public enum FocusPhase { Work, ShortBreak, LongBreak }
public enum FocusEventKind { WorkFinished, BreakFinished, AllFinished }
public readonly record struct FocusEvent(FocusEventKind Kind, int Minutes = 0);

public sealed class Pomodoro
{
    public FocusPhase Phase { get; private set; }
    public int Completed { get; private set; }
    public Countdown Countdown { get; private set; }

    public Pomodoro(FocusConfig c) => Countdown = new(c.Work * 60);

    public void SetWork(int minutes) { if (Phase == FocusPhase.Work) Countdown.SetDuration(minutes * 60); }
    public void Toggle(DateTimeOffset now) => Countdown.Toggle(now);
    public void Reset(FocusConfig c) { Phase = FocusPhase.Work; Completed = 0; Countdown = new(c.Work * 60); }

    /// <summary>Moves on without recording the current phase. Keeps running if it was running.</summary>
    public void Skip(FocusConfig c, DateTimeOffset now)
    {
        var running = Countdown.IsRunning;
        if (Phase == FocusPhase.Work) Completed++;
        Begin(NextPhase(c), c);
        if (running) Countdown.Toggle(now);
    }

    /// <summary>Call on every tick. Starts the next phase by itself until all sessions are done.</summary>
    public FocusEvent? Tick(FocusConfig c, DateTimeOffset now)
    {
        var minutes = (int)(Countdown.Duration / 60);
        if (!Countdown.FinishIfDue(now)) return null;
        if (Phase != FocusPhase.Work)
        {
            Begin(FocusPhase.Work, c);
            Countdown.Toggle(now);
            return new(FocusEventKind.BreakFinished);
        }
        Completed++;
        if (Completed >= c.Total) { Reset(c); return new(FocusEventKind.AllFinished, minutes); }
        Begin(NextPhase(c), c);
        Countdown.Toggle(now);
        return new(FocusEventKind.WorkFinished, minutes);
    }

    private FocusPhase NextPhase(FocusConfig c) =>
        Phase != FocusPhase.Work ? FocusPhase.Work : Completed % Math.Max(1, c.BeforeLong) == 0 ? FocusPhase.LongBreak : FocusPhase.ShortBreak;

    private void Begin(FocusPhase p, FocusConfig c)
    {
        Phase = p;
        Countdown = new((p switch { FocusPhase.Work => c.Work, FocusPhase.ShortBreak => c.ShortBreak, _ => c.LongBreak }) * 60);
    }
}

public sealed class Stopwatch
{
    private double accumulated;
    private DateTimeOffset? startedAt;
    public bool IsRunning => startedAt is not null;
    public bool IsActive => IsRunning || accumulated > 0;
    public double Elapsed(DateTimeOffset now) => accumulated + (startedAt is { } s ? Math.Max(0, (now - s).TotalSeconds) : 0);
    public void Toggle(DateTimeOffset now)
    {
        if (IsRunning) { accumulated = Elapsed(now); startedAt = null; } else startedAt = now;
    }
    public void Reset() { accumulated = 0; startedAt = null; }
}
