using System.Text.RegularExpressions;

namespace KeepAlive;

/// <summary>
/// Reads your status from the log new Teams keeps on the PC. Teams writes a line like
/// <c>... BroadcastGlobalState: New Global State Event: ... { availability: Away, ...</c> every few minutes
/// and whenever the status changes. Only those lines are looked at; nothing is sent anywhere.
/// </summary>
public static partial class TeamsLog
{
    /// <summary>Teams' status in a log line, such as "Available" or "Away", or null if the line has none.</summary>
    public static string? Availability(string line)
    {
        if (!line.Contains("GlobalState", StringComparison.Ordinal)) return null;
        var m = AvailabilityPattern().Match(line);
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>The status the last such line in <paramref name="text"/> shows, or null.</summary>
    public static string? LastAvailability(string text)
    {
        string? last = null;
        foreach (var line in text.Split('\n'))
            if (Availability(line) is { } a) last = a;
        return last;
    }

    /// <summary>Statuses that mean Teams thinks you've stepped away.</summary>
    public static bool IsAway(string availability) =>
        availability is "Away" or "BeRightBack" or "Offline";

    /// <summary>"BeRightBack" → "Be right back", "DoNotDisturb" → "Do not disturb".</summary>
    public static string Describe(string availability) => availability switch
    {
        "BeRightBack" => "Be right back",
        "DoNotDisturb" => "Do not disturb",
        "InACall" => "In a call",
        "InAMeeting" => "In a meeting",
        "AppearOffline" => "Offline",
        _ => availability,
    };

    [GeneratedRegex(@"\{\s*availability:\s*(\w+)")]
    private static partial Regex AvailabilityPattern();
}
