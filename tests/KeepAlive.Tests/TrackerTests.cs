namespace KeepAlive.Tests;

public class TrackerTests
{
    static readonly DateTimeOffset T0 = new(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(3));
    static readonly TimeSpan Check = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Runs checks every 10 s while the user is away for <paramref name="away"/>, asking <paramref name="covering"/>
    /// at each check whether KeepAlive is covering them, then one check just after they come back.
    /// </summary>
    static Absence? AwayFor(TimeSpan away, Func<TimeSpan, bool> covering)
    {
        var tracker = new Tracker();
        Assert.Null(tracker.Observe(T0, TimeSpan.Zero, covering(TimeSpan.Zero)));
        for (var t = Check; t < away; t += Check)
            Assert.Null(tracker.Observe(T0 + t, t, covering(t)));
        // Back at T0 + away; the next check is 3 s later.
        return tracker.Observe(T0 + away + TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3), true);
    }

    [Fact]
    public void Fully_covered_absence()
    {
        var a = AwayFor(TimeSpan.FromMinutes(18), _ => true)!.Value;
        Assert.Equal(T0, a.Started);
        Assert.Equal(TimeSpan.FromMinutes(18), a.Duration);
        Assert.Equal(TimeSpan.FromMinutes(18), a.Covered);
        Assert.True(a.Fully);
    }

    [Fact]
    public void Covered_only_until_KeepAlive_stopped()
    {
        // Short breaks only, 30 minutes, then a 52 minute absence.
        var a = AwayFor(TimeSpan.FromMinutes(52), t => t < TimeSpan.FromMinutes(30))!.Value;
        Assert.Equal(TimeSpan.FromMinutes(52), a.Duration);
        Assert.InRange(a.Covered, TimeSpan.FromMinutes(29.5), TimeSpan.FromMinutes(30));
        Assert.False(a.Fully);
    }

    [Fact]
    public void Resuming_later_in_the_absence_doesnt_count()
    {
        // Lunch break from minute 10 to 40 of a 60 minute absence: covered for the first 10 only.
        var a = AwayFor(TimeSpan.FromMinutes(60), t => t < TimeSpan.FromMinutes(10) || t >= TimeSpan.FromMinutes(40))!.Value;
        Assert.InRange(a.Covered, TimeSpan.FromMinutes(9.5), TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Short_absences_arent_reported() =>
        Assert.Null(AwayFor(TimeSpan.FromMinutes(4), _ => true));

    [Fact]
    public void Nothing_to_report_when_KeepAlive_was_off() =>
        Assert.Null(AwayFor(TimeSpan.FromMinutes(20), _ => false));

    [Fact]
    public void Each_absence_is_reported_once()
    {
        var tracker = new Tracker();
        tracker.Observe(T0, TimeSpan.Zero, true);
        tracker.Observe(T0 + TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(10), true);
        Assert.NotNull(tracker.Observe(T0 + TimeSpan.FromMinutes(11), TimeSpan.FromSeconds(5), true));
        Assert.Null(tracker.Observe(T0 + TimeSpan.FromMinutes(11) + Check, TimeSpan.FromSeconds(15), true));
    }
}
