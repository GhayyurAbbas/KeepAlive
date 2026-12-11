using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeepAlive.Tests;

/// <summary>Rules and status are saved in settings.json with these options (see the app's Settings class).</summary>
public class RulesJsonTests
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public void Rules_round_trip()
    {
        var rules = new Rules
        {
            WorkHours = new WorkHours([DayOfWeek.Sunday, DayOfWeek.Thursday], new TimeRange(new TimeOnly(8, 30), new TimeOnly(16, 0))),
            Breaks = [new TimeRange(new TimeOnly(13, 0), new TimeOnly(13, 30))],
            TurnOffAfter = TimeSpan.FromHours(8),
            CoverAwayUpTo = TimeSpan.FromMinutes(30),
            PauseBelowBattery = 20,
            NudgeAfter = TimeSpan.FromSeconds(90),
        };
        var json = JsonSerializer.Serialize(rules, Json);
        Assert.Contains("\"Sunday\"", json); // readable when edited by hand
        var back = JsonSerializer.Deserialize<Rules>(json, Json)!;

        Assert.Equal(rules.WorkHours.Days, back.WorkHours!.Days);
        Assert.Equal(rules.WorkHours.Hours, back.WorkHours.Hours);
        Assert.Equal(rules.Breaks, back.Breaks);
        Assert.Equal(rules.TurnOffAfter, back.TurnOffAfter);
        Assert.Equal(rules.CoverAwayUpTo, back.CoverAwayUpTo);
        Assert.Equal(rules.PauseBelowBattery, back.PauseBelowBattery);
        Assert.Equal(rules.NudgeAfter, back.NudgeAfter);
    }

    [Fact]
    public void Empty_rules_round_trip_as_no_rules()
    {
        var back = JsonSerializer.Deserialize<Rules>(JsonSerializer.Serialize(new Rules(), Json), Json)!;
        Assert.Null(back.WorkHours);
        Assert.Empty(back.Breaks);
        Assert.Null(back.TurnOffAfter);
        Assert.Null(back.PauseBelowBattery);
    }

    [Fact]
    public void Status_round_trips()
    {
        var s = Status.For(TimeSpan.FromHours(2), new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(3)));
        Assert.Equal(s, JsonSerializer.Deserialize<Status>(JsonSerializer.Serialize(s, Json), Json));
    }
}
