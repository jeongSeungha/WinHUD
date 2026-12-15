using WinHud.Core.Display;

namespace WinHud.Core.Tests.Display;

public class DisplayRulesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0.0, ThresholdLevel.Normal)]
    [InlineData(79.9, ThresholdLevel.Normal)]
    [InlineData(80.0, ThresholdLevel.Warn)]
    [InlineData(94.9, ThresholdLevel.Warn)]
    [InlineData(95.0, ThresholdLevel.Critical)]
    [InlineData(100.0, ThresholdLevel.Critical)]
    public void Usage_is_classified_against_warn_and_critical(double percent, ThresholdLevel expected)
    {
        Assert.Equal(expected, Thresholds.Classify(percent, warn: 80, critical: 95));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3000, false)]
    [InlineData(3001, true)]
    public void Reading_is_stale_once_older_than_three_intervals(int ageMilliseconds, bool expected)
    {
        var now = Start.AddMilliseconds(ageMilliseconds);

        Assert.Equal(expected, Freshness.IsStale(Start, TimeSpan.FromSeconds(1), now));
    }

    [Theory]
    [InlineData(23.4, "23%")]
    [InlineData(99.5, "100%")]
    [InlineData(0.0, "0%")]
    public void Percent_is_rounded_to_a_whole_number(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Percent(value));
    }

    [Theory]
    [InlineData(47.6, "48°")]
    [InlineData(41.0, "41°")]
    public void Temperature_is_rounded_to_a_whole_degree(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Temperature(value));
    }

    [Theory]
    [InlineData(0.0, "0 B/s")]
    [InlineData(-5.0, "0 B/s")]
    [InlineData(512.0, "512 B/s")]
    [InlineData(1023.9, "1.0 KB/s")]
    [InlineData(1536.0, "1.5 KB/s")]
    [InlineData(2202009.6, "2.1 MB/s")]
    [InlineData(3221225472.0, "3.0 GB/s")]
    [InlineData(5497558138880.0, "5120.0 GB/s")]
    public void Rate_picks_the_largest_fitting_unit(double bytesPerSecond, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Rate(bytesPerSecond));
    }

    [Fact]
    public void Missing_value_is_shown_as_a_dash()
    {
        Assert.Equal("—", DisplayFormat.Missing);
    }
}
