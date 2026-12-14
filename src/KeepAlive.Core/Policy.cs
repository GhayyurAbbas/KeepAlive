namespace KeepAlive;

public enum Mode
{
    /// <summary>KeepAlive does nothing; Windows and your apps behave as usual.</summary>
    Off,
    /// <summary>Keep you available until you turn it off, within the <see cref="Rules"/>.</summary>
    On,
    /// <summary>Keep you available until <see cref="Status.Until"/>, then turn off.</summary>
    Until,
}

/// <summary>What the user asked for.</summary>
/// <param name="Since">When it was turned on, for <see cref="Rules.TurnOffAfter"/>.</param>
public sealed record Status(Mode Mode, DateTimeOffset? Until = null, DateTimeOffset? Since = null)
{
    public static readonly Status Off = new(Mode.Off);

    public static Status On(DateTimeOffset now) => new(Mode.On, Since: now);

    public static Status For(TimeSpan duration, DateTimeOffset now) => new(Mode.Until, now + duration, now);

    /// <summary>Until the next time the clock shows <paramref name="time"/>: today, or tomorrow if it has passed.</summary>
    public static Status UntilTime(TimeOnly time, DateTimeOffset now)
    {
        var at = now.Date + time.ToTimeSpan();
        if (at <= now.DateTime) at = at.AddDays(1);
        return new(Mode.Until, new DateTimeOffset(at, now.Offset), now);
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsOn => Mode != Mode.Off;

    /// <summary>Time left in <see cref="Mode.Until"/>, otherwise null.</summary>
    public TimeSpan? Remaining(DateTimeOffset now) =>
        Mode == Mode.Until && Until is { } u ? (u > now ? u - now : TimeSpan.Zero) : null;
}

/// <summary>The PC's state at one moment.</summary>
/// <param name="Now">The current time, in the PC's time zone (work hours and breaks go by its clock time).</param>
/// <param name="Idle">Time since the last keyboard or mouse input, as Windows counts it.</param>
/// <param name="Locked">The Windows session is locked (Win+L, or the lock screen after sleep).</param>
/// <param name="BatteryPercent">Charge left while running on battery; null when plugged in or without a battery.</param>
/// <param name="AwayFor">
/// Time since the user's own last input, not counting KeepAlive's. Null means the same as <paramref name="Idle"/>.
/// </param>
/// <param name="ChatAppRunning">Whether one of <see cref="Rules.ChatApps"/> is running; null when not checked.</param>
public readonly record struct Conditions(DateTimeOffset Now, TimeSpan Idle, bool Locked = false, int? BatteryPercent = null,
    TimeSpan? AwayFor = null, bool? ChatAppRunning = null);

public enum Act
{
    /// <summary>KeepAlive is off: let Windows sleep and let apps show you as away.</summary>
    Release,
    /// <summary>KeepAlive is on, but a rule says not now (a break, outside work hours, locked, low battery). Same effect as Release.</summary>
    Pause,
    /// <summary>Keep the PC awake, but you used it recently, so no input is needed.</summary>
    Hold,
    /// <summary>You've been idle long enough that apps may soon show you as away: reset the idle time.</summary>
    Nudge,
    /// <summary>The time set, or the time limit, is up: turn off.</summary>
    Expire,
}

/// <summary>Why KeepAlive is paused.</summary>
public enum PauseReason { None, Locked, LowBattery, OutsideWorkHours, Break, LongAbsence, NoChatApp }

/// <param name="Reason">Short, for the log.</param>
/// <param name="Next">When this pause ends or the current stretch of work hours does, if known.</param>
public readonly record struct Decision(Act Act, string Reason, DateTime? Next = null, PauseReason Pause = PauseReason.None);

/// <summary>Decides, from what the user asked for, the rules and the PC's state, what KeepAlive does right now.</summary>
public static class Policy
{
    /// <summary>
    /// Idle time after which KeepAlive resets the idle time. Teams shows you as away after 5 minutes;
    /// acting well before that leaves room for a missed check (sleep, a busy PC).
    /// </summary>
    public static readonly TimeSpan DefaultNudgeAfter = TimeSpan.FromMinutes(1);

    public static Decision Decide(Status status, Conditions now, Rules rules)
    {
        if (status.Mode == Mode.Off) return new(Act.Release, "Off");
        if (status.Mode == Mode.Until && (status.Until is not { } until || now.Now >= until))
            return new(Act.Expire, "The time you set is up");
        if (status.Mode == Mode.On && rules.WorkHours is null && rules.TurnOffAfter is { } limit && status.Since is { } since
            && now.Now - since >= limit)
            return new(Act.Expire, $"Turned off after {Format(limit)}, the time limit");

        // A locked PC stays locked: KeepAlive never works around the lock screen.
        if (now.Locked) return new(Act.Pause, "The PC is locked", Pause: PauseReason.Locked);
        if (rules.PauseBelowBattery is { } min && now.BatteryPercent is { } pct && pct < min)
            return new(Act.Pause, $"The battery is low ({pct}%)", Pause: PauseReason.LowBattery);
        // Nobody to stay available for: let the PC sleep. Like the battery, this applies to every mode.
        if (rules.OnlyWhileChatAppRuns && now.ChatAppRunning == false)
            return new(Act.Pause, "No chat app is running", Pause: PauseReason.NoChatApp);

        var local = now.Now.DateTime; // clock time in the PC's time zone
        DateTime? workEnd = null;
        if (status.Mode == Mode.On)
        {
            if (rules.WorkHours is { } hours)
            {
                workEnd = hours.EndOfCurrent(local);
                if (workEnd is null) return new(Act.Pause, "Outside your work hours", hours.NextStart(local), PauseReason.OutsideWorkHours);
            }
            var t = TimeOnly.FromDateTime(local);
            foreach (var b in rules.Breaks)
                if (b.Contains(t))
                {
                    var end = local.Date + b.End.ToTimeSpan();
                    return new(Act.Pause, "On a break", end > local ? end : end.AddDays(1), PauseReason.Break);
                }

            // Short breaks only: past the limit, the user isn't stepping away, they're gone.
            if (rules.CoverAwayUpTo is { } cover && (now.AwayFor ?? now.Idle) >= cover)
                return new(Act.Pause, $"Away for over {Format(cover)}", Pause: PauseReason.LongAbsence);
        }

        if (now.Idle >= rules.NudgeAfter) return new(Act.Nudge, $"Idle for {Format(now.Idle)}", workEnd);
        return new(Act.Hold, "You're using the PC", workEnd);
    }

    /// <summary>"45 s", "3 min", "1 h 20 min".</summary>
    public static string Format(TimeSpan t)
    {
        if (t < TimeSpan.FromMinutes(1)) return $"{(int)t.TotalSeconds} s";
        if (t < TimeSpan.FromHours(1)) return $"{(int)t.TotalMinutes} min";
        int h = (int)t.TotalHours, m = t.Minutes;
        return m == 0 ? $"{h} h" : $"{h} h {m} min";
    }
}
