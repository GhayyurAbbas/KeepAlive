namespace KeepAlive;

/// <summary>A daily time of day range. If <see cref="End"/> is earlier than <see cref="Start"/>, it runs past midnight.</summary>
public sealed record TimeRange(TimeOnly Start, TimeOnly End)
{
    public bool Overnight => End < Start;

    public bool Contains(TimeOnly t) => Overnight ? t >= Start || t < End : t >= Start && t < End;
}

/// <summary>
/// The days and hours you work. A range past midnight (a night shift) belongs to the day it starts on:
/// Monday 22:00–06:00 covers Monday night and early Tuesday.
/// </summary>
public sealed record WorkHours(IReadOnlyList<DayOfWeek> Days, TimeRange Hours)
{
    public static WorkHours Default => new(
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
        new TimeRange(new TimeOnly(9, 0), new TimeOnly(18, 0)));

    public bool Contains(DateTime local)
    {
        var t = TimeOnly.FromDateTime(local);
        if (!Hours.Overnight) return Days.Contains(local.DayOfWeek) && Hours.Contains(t);
        return (t >= Hours.Start && Days.Contains(local.DayOfWeek))
            || (t < Hours.End && Days.Contains(local.AddDays(-1).DayOfWeek));
    }

    /// <summary>When the current stretch of work hours ends, or null outside work hours.</summary>
    public DateTime? EndOfCurrent(DateTime local)
    {
        if (!Contains(local)) return null;
        var end = local.Date + Hours.End.ToTimeSpan();
        return end > local ? end : end.AddDays(1);
    }

    /// <summary>When work hours next start after <paramref name="local"/>, or null if no day is chosen.</summary>
    public DateTime? NextStart(DateTime local)
    {
        for (int d = 0; d <= 7; d++)
        {
            var day = local.Date.AddDays(d);
            var start = day + Hours.Start.ToTimeSpan();
            if (start > local && Days.Contains(day.DayOfWeek)) return start;
        }
        return null;
    }
}

/// <summary>When KeepAlive should hold back, even though it's on. Every rule is optional.</summary>
public sealed class Rules
{
    /// <summary>"On" only works during these hours. "On for a while" always works: it's an explicit request.</summary>
    public WorkHours? WorkHours { get; set; }

    /// <summary>Daily breaks (e.g. lunch) when apps should show you as away. Like work hours, only for "On".</summary>
    public List<TimeRange> Breaks { get; set; } = new();

    /// <summary>
    /// Short breaks only: cover you until you've been away this long (since your own last input), then let apps
    /// show you as away. For "On" only; "On for a while" is an explicit request.
    /// </summary>
    public TimeSpan? CoverAwayUpTo { get; set; }

    /// <summary>Turn "On" off after this long, so it's never left on all night. Not used with work hours, which already end each day.</summary>
    public TimeSpan? TurnOffAfter { get; set; }

    /// <summary>Pause unless one of <see cref="ChatApps"/> is running: no chat app, nobody to stay available for.</summary>
    public bool OnlyWhileChatAppRuns { get; set; }

    /// <summary>Process names (without .exe) that count as chat apps.</summary>
    public List<string> ChatApps { get; set; } = [.. DefaultChatApps];

    /// <summary>New and classic Teams, Slack, Zoom, Webex, Skype for Business.</summary>
    public static readonly IReadOnlyList<string> DefaultChatApps = ["ms-teams", "Teams", "slack", "Zoom", "CiscoCollabHost", "webex", "lync"];

    /// <summary>Pause while on battery below this percentage.</summary>
    public int? PauseBelowBattery { get; set; }

    /// <summary>Idle time after which KeepAlive resets the idle time.</summary>
    public TimeSpan NudgeAfter { get; set; } = Policy.DefaultNudgeAfter;
}
