namespace KeepAlive.Tests;

public class TeamsLogTests
{
    // As new Teams writes them (shortened).
    const string Global = "2026-12-14T07:52:22.916495+04:00 0x0000dd34 <INFO> native_modules::UserDataCrossCloudModule: " +
                          "BroadcastGlobalState: New Global State Event: UserDataGlobalState total number of users: 4 { availability: {0}, unread notifications: 0 }";
    const string Action = "2026-12-14T07:49:03.010535+04:00 0x0000dd34 <INFO> native_modules::UserDataCrossCloudModule: " +
                          "Received Action: UserPresenceAction: {cloud_context: https://teams.microsoft.com, availability: Available}";

    static string Line(string availability) => Global.Replace("{0}", availability);

    [Theory]
    [InlineData("Available")]
    [InlineData("Away")]
    [InlineData("BeRightBack")]
    [InlineData("DoNotDisturb")]
    public void Reads_the_status_from_global_state_lines(string availability) =>
        Assert.Equal(availability, TeamsLog.Availability(Line(availability)));

    [Fact]
    public void Ignores_other_lines()
    {
        Assert.Null(TeamsLog.Availability(Action)); // what the user asked for, not what Teams shows
        Assert.Null(TeamsLog.Availability("2026-12-14T07:52:22 <INFO> something else entirely"));
        Assert.Null(TeamsLog.Availability(""));
    }

    [Fact]
    public void The_last_line_wins()
    {
        var text = string.Join("\r\n", Line("Available"), Action, Line("Away"), "unrelated");
        Assert.Equal("Away", TeamsLog.LastAvailability(text));
        Assert.Null(TeamsLog.LastAvailability("nothing here"));
    }

    [Fact]
    public void Away_statuses()
    {
        Assert.True(TeamsLog.IsAway("Away"));
        Assert.True(TeamsLog.IsAway("BeRightBack"));
        Assert.False(TeamsLog.IsAway("Available"));
        Assert.False(TeamsLog.IsAway("Busy"));
        Assert.Equal("Be right back", TeamsLog.Describe("BeRightBack"));
        Assert.Equal("Available", TeamsLog.Describe("Available"));
    }
}
