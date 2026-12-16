namespace WinHud.Sources.Windows.Tests;

public class PercentTests
{
    [Theory]
    [InlineData(-5.0, 0.0)]
    [InlineData(42.5, 42.5)]
    [InlineData(130.0, 100.0)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(double.PositiveInfinity, 0.0)]
    public void Clamp_keeps_values_between_zero_and_one_hundred(double value, double expected)
    {
        Assert.Equal(expected, Percent.Clamp(value));
    }
}
