namespace KeepAlive.Tests;

public class PolicyTests
{
    // Friday 11 December 2026, 9:00 in UTC+3.
    static readonly DateTimeOffset T0 = new(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(3));
    static readonly TimeSpan After = Policy.DefaultNudgeAfter;

    static Decision Decide(Status s, TimeSpan idle, bool locked = false, DateTimeOffset? now = null, Rules? rules = null, int? battery = null) =>
        Policy.Decide(s, new Conditions(now ?? T0, idle, locked, battery), rules ?? new Rules());

    static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(3));
    static TimeOnly T(int h, int m = 0) => new(h, m);

    [Fact]
    public void Off_releases_even_when_idle() => Assert.Equal(Act.Release, Decide(Status.Off, TimeSpan.FromHours(1)).Act);

    [Fact]
    public void On_holds_while_the_user_is_active() => Assert.Equal(Act.Hold, Decide(Status.On(T0), TimeSpan.FromSeconds(5)).Act);

    [Fact]
    public void On_nudges_once_idle_reaches_the_threshold()
    {
        Assert.Equal(Act.Hold, Decide(Status.On(T0), After - TimeSpan.FromMilliseconds(1)).Act);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After).Act);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), TimeSpan.FromMinutes(30)).Act);
    }

    [Fact]
    public void Threshold_comes_from_the_rules() =>
        Assert.Equal(Act.Hold, Decide(Status.On(T0), After, rules: new Rules { NudgeAfter = TimeSpan.FromMinutes(2) }).Act);

    [Fact]
    public void Locked_pc_is_never_nudged()
    {
        var d = Decide(Status.On(T0), TimeSpan.FromMinutes(10), locked: true);
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(PauseReason.Locked, d.Pause);
    }

    [Fact]
    public void Until_works_before_the_time_and_expires_at_it()
    {
        var s = Status.For(TimeSpan.FromHours(2), T0);
        Assert.Equal(Act.Nudge, Decide(s, After, now: T0.AddMinutes(119)).Act);
        Assert.Equal(Act.Expire, Decide(s, TimeSpan.Zero, now: T0.AddHours(2)).Act);
        Assert.Equal(Act.Expire, Decide(s, TimeSpan.Zero, now: T0.AddHours(5)).Act);
    }

    [Fact]
    public void Until_expires_even_while_locked() =>
        Assert.Equal(Act.Expire, Decide(Status.For(TimeSpan.FromMinutes(30), T0), TimeSpan.Zero, locked: true, now: T0.AddHours(1)).Act);

    [Fact]
    public void Until_without_a_time_expires() => Assert.Equal(Act.Expire, Decide(new Status(Mode.Until), TimeSpan.Zero).Act);

    [Fact]
    public void Remaining_counts_down_and_stops_at_zero()
    {
        var s = Status.For(TimeSpan.FromMinutes(90), T0);
        Assert.Equal(TimeSpan.FromMinutes(60), s.Remaining(T0.AddMinutes(30)));
        Assert.Equal(TimeSpan.Zero, s.Remaining(T0.AddHours(3)));
        Assert.Null(Status.On(T0).Remaining(T0));
    }

    // Work hours

    static Rules Weekdays9to6 => new() { WorkHours = WorkHours.Default };

    [Fact]
    public void Work_hours_allow_on_during_them_and_say_when_they_end()
    {
        var d = Decide(Status.On(T0), After, now: At(11, 10), rules: Weekdays9to6);
        Assert.Equal(Act.Nudge, d.Act);
        Assert.Equal(new DateTime(2026, 12, 11, 18, 0, 0), d.Next);
    }

    [Fact]
    public void Work_hours_pause_on_in_the_evening_until_the_next_morning()
    {
        var d = Decide(Status.On(T0), After, now: At(10, 19), rules: Weekdays9to6); // Thursday evening
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(PauseReason.OutsideWorkHours, d.Pause);
        Assert.Equal(new DateTime(2026, 12, 11, 9, 0, 0), d.Next);
    }

    [Fact]
    public void Work_hours_pause_at_the_weekend_until_monday()
    {
        var d = Decide(Status.On(T0), After, now: At(12, 10), rules: Weekdays9to6); // Saturday
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(new DateTime(2026, 12, 14, 9, 0, 0), d.Next);
    }

    [Fact]
    public void Work_hours_end_is_exclusive()
    {
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(11, 17, 59), rules: Weekdays9to6).Act);
        Assert.Equal(Act.Pause, Decide(Status.On(T0), After, now: At(11, 18), rules: Weekdays9to6).Act);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(11, 9), rules: Weekdays9to6).Act);
    }

    [Fact]
    public void Sunday_to_thursday_week_is_supported()
    {
        var rules = new Rules { WorkHours = new WorkHours(
            [DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday],
            new TimeRange(T(8), T(16))) };
        Assert.Equal(Act.Pause, Decide(Status.On(T0), After, now: At(11, 10), rules: rules).Act); // Friday
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(13, 10), rules: rules).Act); // Sunday
    }

    [Fact]
    public void Night_shift_belongs_to_the_day_it_starts()
    {
        var rules = new Rules { WorkHours = new WorkHours([DayOfWeek.Friday], new TimeRange(T(22), T(6))) };
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(11, 23), rules: rules).Act);  // Friday night
        var early = Decide(Status.On(T0), After, now: At(12, 3), rules: rules);                    // early Saturday
        Assert.Equal(Act.Nudge, early.Act);
        Assert.Equal(new DateTime(2026, 12, 12, 6, 0, 0), early.Next);
        Assert.Equal(Act.Pause, Decide(Status.On(T0), After, now: At(11, 3), rules: rules).Act);   // early Friday: Thursday isn't a work day
        Assert.Equal(Act.Pause, Decide(Status.On(T0), After, now: At(12, 23), rules: rules).Act);  // Saturday night
    }

    [Fact]
    public void Work_hours_with_no_days_always_pause()
    {
        var d = Decide(Status.On(T0), After, rules: new Rules { WorkHours = new WorkHours([], new TimeRange(T(9), T(18))) });
        Assert.Equal(Act.Pause, d.Act);
        Assert.Null(d.Next);
    }

    [Fact]
    public void On_for_a_while_ignores_work_hours_and_breaks()
    {
        var rules = new Rules { WorkHours = WorkHours.Default, Breaks = [new TimeRange(T(20), T(21))] };
        var evening = At(11, 20, 30);
        Assert.Equal(Act.Nudge, Decide(Status.For(TimeSpan.FromHours(2), evening), After, now: evening, rules: rules).Act);
    }

    // Breaks

    [Fact]
    public void Break_pauses_and_says_when_it_ends()
    {
        var rules = new Rules { Breaks = [new TimeRange(T(13), T(14))] };
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(11, 12, 59), rules: rules).Act);
        var d = Decide(Status.On(T0), After, now: At(11, 13, 30), rules: rules);
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(PauseReason.Break, d.Pause);
        Assert.Equal(new DateTime(2026, 12, 11, 14, 0, 0), d.Next);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: At(11, 14), rules: rules).Act);
    }

    [Fact]
    public void Break_past_midnight_ends_the_next_day()
    {
        var d = Decide(Status.On(T0), After, now: At(11, 23, 30), rules: new Rules { Breaks = [new TimeRange(T(23), T(1))] });
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(new DateTime(2026, 12, 12, 1, 0, 0), d.Next);
    }

    // Time limit

    [Fact]
    public void Time_limit_turns_on_off()
    {
        var rules = new Rules { TurnOffAfter = TimeSpan.FromHours(8) };
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, now: T0.AddHours(7.9), rules: rules).Act);
        Assert.Equal(Act.Expire, Decide(Status.On(T0), After, now: T0.AddHours(8), rules: rules).Act);
    }

    [Fact]
    public void Time_limit_is_not_used_with_work_hours()
    {
        var rules = new Rules { WorkHours = WorkHours.Default, TurnOffAfter = TimeSpan.FromHours(8) };
        Assert.Equal(Act.Nudge, Decide(Status.On(At(7, 9)), After, now: At(11, 10), rules: rules).Act);
    }

    [Fact]
    public void Time_limit_doesnt_apply_without_a_start_time() =>
        Assert.Equal(Act.Nudge, Decide(new Status(Mode.On), After, now: T0.AddDays(3), rules: new Rules { TurnOffAfter = TimeSpan.FromHours(1) }).Act);

    // Short breaks only

    static Decision DecideAway(Status s, TimeSpan idle, TimeSpan awayFor, Rules rules) =>
        Policy.Decide(s, new Conditions(T0, idle, AwayFor: awayFor), rules);

    static Rules Cover30 => new() { CoverAwayUpTo = TimeSpan.FromMinutes(30) };

    [Fact]
    public void Short_breaks_are_covered()
    {
        // KeepAlive's own nudges keep Windows' idle time low; what counts is the user's own last input.
        Assert.Equal(Act.Nudge, DecideAway(Status.On(T0), After, TimeSpan.FromMinutes(29), Cover30).Act);
    }

    [Fact]
    public void Long_absence_pauses_until_the_user_is_back()
    {
        var d = DecideAway(Status.On(T0), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(30), Cover30);
        Assert.Equal(Act.Pause, d.Act);
        Assert.Equal(PauseReason.LongAbsence, d.Pause);
        Assert.Null(d.Next);
        Assert.Equal(Act.Hold, DecideAway(Status.On(T0), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2), Cover30).Act);
    }

    [Fact]
    public void Away_time_defaults_to_idle_time() =>
        Assert.Equal(PauseReason.LongAbsence, Decide(Status.On(T0), TimeSpan.FromHours(1), rules: Cover30).Pause);

    [Fact]
    public void On_for_a_while_covers_any_absence() =>
        Assert.Equal(Act.Nudge, DecideAway(Status.For(TimeSpan.FromHours(2), T0), After, TimeSpan.FromMinutes(90), Cover30).Act);

    [Fact]
    public void Work_hours_and_breaks_explain_a_pause_before_long_absence()
    {
        var rules = new Rules { CoverAwayUpTo = TimeSpan.FromMinutes(30), Breaks = [new TimeRange(T(8), T(10))] };
        Assert.Equal(PauseReason.Break, DecideAway(Status.On(T0), After, TimeSpan.FromHours(1), rules).Pause);
    }

    // Battery

    [Fact]
    public void Low_battery_pauses_but_charging_or_no_rule_does_not()
    {
        var rules = new Rules { PauseBelowBattery = 20 };
        Assert.Equal(PauseReason.LowBattery, Decide(Status.On(T0), After, rules: rules, battery: 19).Pause);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, rules: rules, battery: 20).Act);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, rules: rules, battery: null).Act);
        Assert.Equal(Act.Nudge, Decide(Status.On(T0), After, battery: 5).Act);
    }

    [Fact]
    public void Low_battery_pauses_on_for_a_while_too() =>
        Assert.Equal(Act.Pause, Decide(Status.For(TimeSpan.FromHours(1), T0), After, rules: new Rules { PauseBelowBattery = 20 }, battery: 10).Act);

    [Theory]
    [InlineData(45, "45 s")]
    [InlineData(180, "3 min")]
    [InlineData(3600, "1 h")]
    [InlineData(4800, "1 h 20 min")]
    public void Format_is_short(int seconds, string expected) => Assert.Equal(expected, Policy.Format(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Only_while_a_chat_app_runs()
    {
        var rules = new Rules { OnlyWhileChatAppRuns = true };
        var noApp = Policy.Decide(Status.On(T0), new Conditions(T0, TimeSpan.FromMinutes(2), ChatAppRunning: false), rules);
        Assert.Equal(Act.Pause, noApp.Act);
        Assert.Equal(PauseReason.NoChatApp, noApp.Pause);
        Assert.Equal(Act.Nudge, Policy.Decide(Status.On(T0), new Conditions(T0, TimeSpan.FromMinutes(2), ChatAppRunning: true), rules).Act);
        // "For a while" too: with no chat app there's nobody to stay available for.
        Assert.Equal(Act.Pause, Policy.Decide(Status.For(TimeSpan.FromHours(1), T0), new Conditions(T0, TimeSpan.FromMinutes(2), ChatAppRunning: false), rules).Act);
    }

    [Fact]
    public void Chat_apps_are_ignored_without_the_rule() =>
        Assert.Equal(Act.Nudge, Policy.Decide(Status.On(T0), new Conditions(T0, TimeSpan.FromMinutes(2), ChatAppRunning: false), new Rules()).Act);

    [Fact]
    public void Until_a_time_of_day()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 17, 30, 0, T0.Offset), Status.UntilTime(T(17, 30), T0).Until);
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 9, 0, 0, T0.Offset), Status.UntilTime(T(9), T0).Until); // now: tomorrow
        Assert.Equal(Act.Expire, Decide(Status.UntilTime(T(17, 30), T0), TimeSpan.Zero, now: At(11, 17, 30)).Act);
    }
}
