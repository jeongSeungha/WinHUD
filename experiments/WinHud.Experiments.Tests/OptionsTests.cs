namespace WinHud.Experiments.Tests;

public class OptionsTests
{
    private static readonly string[] Args = { "--smoke", "--out", "a.txt", "--samples", "7", "--bad", "x" };

    [Fact]
    public void Value_returns_the_argument_after_the_name()
    {
        Assert.Equal("a.txt", Options.Value(Args, "--out"));
    }

    [Theory]
    [InlineData("--missing")]
    [InlineData("x")]
    public void Value_is_missing_when_the_name_is_absent_or_last(string name)
    {
        Assert.Null(Options.Value(Args, name));
    }

    [Theory]
    [InlineData("--samples", 7)]
    [InlineData("--missing", 5)]
    [InlineData("--bad", 5)]
    public void Int_parses_the_value_or_falls_back(string name, int expected)
    {
        Assert.Equal(expected, Options.Int(Args, name, 5));
    }

    [Fact]
    public void Has_reports_whether_the_name_is_present()
    {
        Assert.True(Options.Has(Args, "--smoke"));
        Assert.False(Options.Has(Args, "--nope"));
    }
}
