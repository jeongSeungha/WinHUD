using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricReadingTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(9));

    [Fact]
    public void Ok_carries_value_time_and_ok_status()
    {
        var reading = MetricReading<double>.Ok(23.5, Noon);

        Assert.Equal(23.5, reading.Value);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(ReadingStatus.Ok, reading.Status);
        Assert.True(reading.IsOk);
    }

    [Fact]
    public void Failed_has_no_value_and_failed_status()
    {
        var reading = MetricReading<string>.Failed(Noon);

        Assert.Null(reading.Value);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(ReadingStatus.Failed, reading.Status);
        Assert.False(reading.IsOk);
    }

    [Fact]
    public void Unsupported_has_unsupported_status()
    {
        var reading = MetricReading<double>.Unsupported(Noon);

        Assert.Equal(ReadingStatus.Unsupported, reading.Status);
        Assert.False(reading.IsOk);
    }

    [Fact]
    public void Keys_with_the_same_name_are_equal()
    {
        Assert.Equal(new MetricKey<double>("cpu.total"), new MetricKey<double>("cpu.total"));
        Assert.NotEqual(new MetricKey<double>("cpu.total"), new MetricKey<double>("gpu.total"));
    }
}
