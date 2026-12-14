using System.Globalization;
using System.Text.RegularExpressions;

namespace KeepAlive;

/// <summary>What a command line asks for.</summary>
/// <param name="Set">The status to switch to, or null to leave it.</param>
/// <param name="Toggle">Turn on if off, off if on.</param>
/// <param name="Tray">Start without showing the window.</param>
/// <param name="Error">Why the command line couldn't be understood; shown with <see cref="CommandLine.Help"/>.</param>
public sealed record Command(Status? Set = null, bool Toggle = false, bool Tray = false, bool Help = false, string? Error = null)
{
    /// <summary>Changes the status rather than just opening KeepAlive.</summary>
    public bool ChangesStatus => Set is not null || Toggle;
}

/// <summary>
/// <c>KeepAlive.exe --on | --off | --toggle | --for 2h | --until 17:30</c>, so scripts, shortcuts and
/// Task Scheduler can drive KeepAlive. A running KeepAlive is told; otherwise it starts in the tray.
/// </summary>
public static partial class CommandLine
{
    public const string Help =
        "KeepAlive [option]\n\n" +
        "  --on             Keep me available until I turn it off\n" +
        "  --off            Turn off\n" +
        "  --toggle         Turn on or off\n" +
        "  --for <time>     Keep me available for a while: 30m, 2h, 1h30m\n" +
        "  --until <time>   Keep me available until a time of day: 17:30, 5:30pm\n" +
        "  --tray           Start in the tray without opening the window\n\n" +
        "Without an option, KeepAlive opens its window.";

    public static Command Parse(IReadOnlyList<string> args, DateTimeOffset now)
    {
        var command = new Command();
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i].ToLowerInvariant();
            if (a.StartsWith('/')) a = "--" + a[1..]; // Windows style: /on, /for 2h
            switch (a)
            {
                case "--tray": command = command with { Tray = true }; break;
                case "--on": command = command with { Set = Status.On(now) }; break;
                case "--off": command = command with { Set = Status.Off }; break;
                case "--toggle": command = command with { Toggle = true }; break;
                case "--help" or "-h" or "--?" or "-?": return new Command(Help: true);
                case "--for":
                    if (i + 1 >= args.Count || ParseDuration(args[++i]) is not { } d)
                        return Fail("--for needs a time such as 30m, 2h or 1h30m.");
                    command = command with { Set = Status.For(d, now) };
                    break;
                case "--until":
                    if (i + 1 >= args.Count) return Fail("--until needs a time of day such as 17:30 or 5:30pm.");
                    string text = args[++i];
                    // "5:30 pm" may arrive as two arguments.
                    if (i + 1 < args.Count && args[i + 1].ToLowerInvariant() is "am" or "pm") text += args[++i];
                    if (ParseTimeOfDay(text) is not { } t) return Fail($"\"{text}\" isn't a time of day such as 17:30 or 5:30pm.");
                    command = command with { Set = Status.UntilTime(t, now) };
                    break;
                default: return Fail($"Unknown option \"{args[i]}\".");
            }
        }
        return command;

        static Command Fail(string error) => new(Help: true, Error: error);
    }

    /// <summary>"30m", "2h", "1h30m", "90" (minutes), "1:30"; between 1 minute and 7 days.</summary>
    public static TimeSpan? ParseDuration(string text)
    {
        text = text.Trim().ToLowerInvariant();
        TimeSpan? d = null;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)) d = TimeSpan.FromMinutes(minutes);
        else if (Regex.Match(text, @"^(\d{1,3}):([0-5]\d)$") is { Success: true } hm)
            d = new TimeSpan(int.Parse(hm.Groups[1].Value), int.Parse(hm.Groups[2].Value), 0);
        else if (DurationPattern().Match(text) is { Success: true } m && (m.Groups[1].Success || m.Groups[2].Success))
            d = TimeSpan.FromHours(m.Groups[1].Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0)
              + TimeSpan.FromMinutes(m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0);
        return d is { } r && r >= TimeSpan.FromMinutes(1) && r <= TimeSpan.FromDays(7) ? r : null;
    }

    /// <summary>"17:30", "1730", "5:30pm", "5pm", "5 PM".</summary>
    public static TimeOnly? ParseTimeOfDay(string text)
    {
        text = text.Replace(" ", "").ToLowerInvariant();
        var m = TimePattern().Match(text);
        if (!m.Success) return null;
        int h = int.Parse(m.Groups[1].Value), min = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
        string ampm = m.Groups[3].Value;
        if (ampm != "")
        {
            if (h is < 1 or > 12) return null;
            h = h % 12 + (ampm == "pm" ? 12 : 0);
        }
        return h is >= 0 and < 24 && min is >= 0 and < 60 ? new TimeOnly(h, min) : null;
    }

    [GeneratedRegex(@"^(?:(\d+(?:\.\d+)?)h)?(?:(\d+)m(?:in)?)?$")]
    private static partial Regex DurationPattern();

    [GeneratedRegex(@"^(\d{1,2})(?::?(\d{2}))?(am|pm)?$")]
    private static partial Regex TimePattern();
}
