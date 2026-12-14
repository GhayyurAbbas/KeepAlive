namespace KeepAlive;

/// <summary>One time you stepped away from the PC, as KeepAlive saw it.</summary>
/// <param name="Duration">From your last input before leaving to your first input back.</param>
/// <param name="Covered">How long of it KeepAlive kept you available.</param>
public readonly record struct Absence(DateTimeOffset Started, TimeSpan Duration, TimeSpan Covered)
{
    /// <summary>KeepAlive covered you until you came back (give or take a check).</summary>
    public bool Fully => Covered >= Duration - Tracker.Slack;
}

/// <summary>
/// Follows your time away across checks, and tells when you come back how long you were gone and how much of it
/// KeepAlive covered, for the "welcome back" summary.
/// </summary>
public sealed class Tracker
{
    /// <summary>
    /// Absences shorter than this aren't reported: Teams would have kept you available anyway.
    /// </summary>
    public static readonly TimeSpan ReportFrom = TimeSpan.FromMinutes(5);

    /// <summary>Allowance for the time between checks.</summary>
    internal static readonly TimeSpan Slack = TimeSpan.FromSeconds(30);

    DateTimeOffset? _start;           // when the current absence started (the user's last input)
    DateTimeOffset? _coveredUntil;    // the last check during it at which KeepAlive was keeping the user available
    bool _gap;                        // a check during it at which KeepAlive wasn't

    /// <summary>
    /// Call at every check. <paramref name="awayFor"/> is the time since the user's own last input, and
    /// <paramref name="covering"/> whether KeepAlive is keeping them available right now. Returns the absence
    /// that just ended, if the user came back from one worth reporting.
    /// </summary>
    public Absence? Observe(DateTimeOffset now, TimeSpan awayFor, bool covering)
    {
        var start = now - awayFor;
        Absence? ended = null;
        if (_start is { } previous && start - previous > TimeSpan.FromSeconds(1))
        {
            // New input since the last check: the previous absence ended at it.
            var duration = start - previous;
            if (duration >= ReportFrom && _coveredUntil is { } until)
            {
                var covered = _gap ? until - previous : duration;
                ended = new Absence(previous, duration, covered < TimeSpan.Zero ? TimeSpan.Zero : covered > duration ? duration : covered);
            }
            _coveredUntil = null;
            _gap = false;
        }
        _start = start;
        // Teams only notices after a few minutes, so the first stretch of an absence needs no cover.
        if (covering) { if (!_gap) _coveredUntil = now; }
        else if (awayFor >= Policy.DefaultNudgeAfter) _gap = true;
        return ended;
    }
}
