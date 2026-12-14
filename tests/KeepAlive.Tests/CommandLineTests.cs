namespace KeepAlive.Tests;

public class CommandLineTests
{
    // Friday 11 December 2026, 9:00 in UTC+3.
    static readonly DateTimeOffset T0 = new(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(3));

    static Command Parse(params string[] args) => CommandLine.Parse(args, T0);

    [Fact]
    public void No_arguments_just_open_the_window()
    {
        var c = Parse();
        Assert.False(c.ChangesStatus);
        Assert.False(c.Tray);
        Assert.Null(c.Error);
    }

    [Fact]
    public void On_off_and_toggle()
    {
        Assert.Equal(Status.On(T0), Parse("--on").Set);
        Assert.Equal(Status.Off, Parse("--off").Set);
        Assert.True(Parse("--toggle").Toggle);
        Assert.Equal(Status.Off, Parse("/OFF").Set); // Windows style
    }

    [Fact]
    public void Tray_combines_with_a_status() =>
        Assert.Equal(new Command(Status.On(T0), Tray: true), Parse("--tray", "--on"));

    [Theory]
    [InlineData("30m", 30)]
    [InlineData("30min", 30)]
    [InlineData("2h", 120)]
    [InlineData("1h30m", 90)]
    [InlineData("1.5h", 90)]
    [InlineData("90", 90)]
    [InlineData("1:30", 90)]
    public void For_a_while(string text, int minutes) =>
        Assert.Equal(Status.For(TimeSpan.FromMinutes(minutes), T0), Parse("--for", text).Set);

    [Theory]
    [InlineData("0")]
    [InlineData("h")]
    [InlineData("soon")]
    [InlineData("9999h")]
    public void Nonsense_durations_are_refused(string text)
    {
        var c = Parse("--for", text);
        Assert.True(c.Help);
        Assert.NotNull(c.Error);
        Assert.Null(c.Set);
    }

    [Theory]
    [InlineData("17:30", 17, 30)]
    [InlineData("1730", 17, 30)]
    [InlineData("5:30pm", 17, 30)]
    [InlineData("5pm", 17, 0)]
    [InlineData("12am", 0, 0)]
    [InlineData("12pm", 12, 0)]
    [InlineData("9", 9, 0)]
    public void Times_of_day(string text, int h, int m) => Assert.Equal(new TimeOnly(h, m), CommandLine.ParseTimeOfDay(text));

    [Theory]
    [InlineData("25:00")]
    [InlineData("13pm")]
    [InlineData("17:61")]
    [InlineData("noon")]
    public void Nonsense_times_are_refused(string text) => Assert.Null(CommandLine.ParseTimeOfDay(text));

    [Fact]
    public void Until_later_today()
    {
        var s = Parse("--until", "17:30").Set!;
        Assert.Equal(Mode.Until, s.Mode);
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 17, 30, 0, T0.Offset), s.Until);
    }

    [Fact]
    public void Until_a_time_that_has_passed_means_tomorrow() =>
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 8, 0, 0, T0.Offset), Parse("--until", "8:00").Set!.Until);

    [Fact]
    public void Until_with_am_pm_as_a_separate_argument() =>
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 17, 30, 0, T0.Offset), Parse("--until", "5:30", "PM").Set!.Until);

    [Fact]
    public void Missing_values_and_unknown_options_show_help()
    {
        Assert.NotNull(Parse("--for").Error);
        Assert.NotNull(Parse("--until").Error);
        Assert.NotNull(Parse("--sideways").Error);
        Assert.True(Parse("--help").Help);
        Assert.Null(Parse("--help").Error);
    }
}
