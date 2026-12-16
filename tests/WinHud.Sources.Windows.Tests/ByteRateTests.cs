using Microsoft.Extensions.Time.Testing;

namespace WinHud.Sources.Windows.Tests;

public class ByteRateTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void First_reading_has_no_speed()
    {
        var rate = new ByteRate(_time);

        Assert.Equal((0.0, 0.0), rate.Next("eth", 1000, 500));
    }

    [Fact]
    public void Speed_is_bytes_over_elapsed_seconds()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal((2000.0, 500.0), rate.Next("eth", 5000, 1500));
    }

    [Fact]
    public void A_different_interface_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("wifi", 9000, 9000));

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal((100.0, 50.0), rate.Next("wifi", 9100, 9050));
    }

    [Fact]
    public void A_counter_that_went_backwards_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 5000, 5000);
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("eth", 100, 6000));
    }

    [Fact]
    public void A_long_pause_starts_over()
    {
        var rate = new ByteRate(_time);
        rate.Next("eth", 1000, 500);
        _time.Advance(SamplePair.MaxGap + TimeSpan.FromSeconds(1));

        Assert.Equal((0.0, 0.0), rate.Next("eth", 900000, 900000));
    }
}
