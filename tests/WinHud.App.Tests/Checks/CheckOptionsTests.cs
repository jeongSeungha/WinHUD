using WinHud.App.Checks;

namespace WinHud.App.Tests.Checks;

public class CheckOptionsTests
{
    private const string DefaultOut = "default.txt";

    private const string FullscreenOut = "fullscreen.txt";

    private static CheckOptions? Parse(params string[] args) => CheckOptions.Parse(args, DefaultOut, FullscreenOut);

    [Fact]
    public void Without_options_it_runs_a_minute_and_writes_the_default_file()
    {
        Assert.Equal(new CheckOptions(60, DefaultOut, false), Parse());
        Assert.Equal(60, CheckOptions.DefaultSeconds);
    }

    [Fact]
    public void Options_are_read_in_any_order()
    {
        var expected = new CheckOptions(15, "out.txt", true);

        Assert.Equal(expected, Parse("--seconds", "15", "--out", "out.txt", "--smoke"));
        Assert.Equal(expected, Parse("--smoke", "--out", "out.txt", "--seconds", "15"));
    }

    [Fact]
    public void An_option_given_twice_uses_the_last_one()
    {
        Assert.Equal(new CheckOptions(30, "b.txt", false), Parse("--seconds", "20", "--out", "a.txt", "--seconds", "30", "--out", "b.txt"));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(3600)]
    public void The_shortest_and_longest_times_are_accepted(int seconds)
    {
        Assert.Equal(seconds, Parse("--seconds", seconds.ToString())?.Seconds);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("3601")]
    [InlineData("0")]
    [InlineData("-15")]
    [InlineData("+15")]
    [InlineData(" 15")]
    [InlineData("15.5")]
    [InlineData("soon")]
    [InlineData("")]
    public void A_time_that_is_not_a_whole_number_in_range_is_refused(string seconds)
    {
        Assert.Null(Parse("--seconds", seconds));
    }

    [Fact]
    public void An_option_without_its_value_is_refused()
    {
        Assert.Null(Parse("--seconds"));
        Assert.Null(Parse("--out"));
        Assert.Null(Parse("--smoke", "--out"));
        Assert.Null(Parse("--out", ""));
    }

    [Theory]
    [InlineData("--fast")]
    [InlineData("smoke")]
    [InlineData("--SMOKE")]
    [InlineData("out.txt")]
    public void Anything_else_is_refused(string argument)
    {
        Assert.Null(Parse(argument));
        Assert.Null(Parse("--smoke", argument));
    }

    [Fact]
    public void The_value_of_an_option_is_not_read_as_an_option()
    {
        Assert.Equal(new CheckOptions(60, "--smoke", false), Parse("--out", "--smoke"));
        Assert.Equal(new CheckOptions(60, "--fullscreen", false), Parse("--out", "--fullscreen"));
    }

    [Fact]
    public void The_overlay_check_is_not_the_full_screen_one()
    {
        Assert.False(Parse()?.Fullscreen);
        Assert.False(Parse("--smoke", "--seconds", "15")?.Fullscreen);
    }

    [Fact]
    public void The_full_screen_check_runs_half_a_minute_and_writes_its_own_file()
    {
        Assert.Equal(new CheckOptions(30, FullscreenOut, false, true), Parse("--fullscreen"));
        Assert.Equal(30, CheckOptions.FullscreenDefaultSeconds);
    }

    [Fact]
    public void The_full_screen_check_takes_the_same_options_in_any_order()
    {
        var expected = new CheckOptions(15, "out.txt", true, true);

        Assert.Equal(expected, Parse("--fullscreen", "--seconds", "15", "--out", "out.txt", "--smoke"));
        Assert.Equal(expected, Parse("--smoke", "--out", "out.txt", "--seconds", "15", "--fullscreen"));
        Assert.Equal(new CheckOptions(45, FullscreenOut, false, true), Parse("--seconds", "45", "--fullscreen"));
        Assert.Equal(new CheckOptions(30, "out.txt", false, true), Parse("--out", "out.txt", "--fullscreen"));
    }

    [Theory]
    [InlineData("--Fullscreen")]
    [InlineData("fullscreen")]
    [InlineData("--full-screen")]
    public void Fullscreen_is_spelled_one_way(string argument)
    {
        Assert.Null(Parse(argument));
    }
}
