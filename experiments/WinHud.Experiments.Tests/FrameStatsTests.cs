using WinHud.Experiments.RenderProbe;

namespace WinHud.Experiments.Tests;

public class FrameStatsTests
{
    private static List<TimeSpan> Timeline(IEnumerable<double> intervalsMs)
    {
        var time = TimeSpan.Zero;
        var result = new List<TimeSpan> { time };
        foreach (var interval in intervalsMs)
        {
            time += TimeSpan.FromMilliseconds(interval);
            result.Add(time);
        }

        return result;
    }

    private static IEnumerable<double> Repeat(double intervalMs, int count) => Enumerable.Repeat(intervalMs, count);

    [Fact]
    public void Steady_ten_millisecond_frames_are_100_fps_and_pass()
    {
        var stats = FrameStats.From(Timeline(Repeat(10, 200)));

        Assert.Equal(201, stats.Frames);
        Assert.Equal(2.0, stats.Seconds, 6);
        Assert.Equal(100.0, stats.AverageFps, 6);
        Assert.Equal(10.0, stats.P99IntervalMs, 6);
        Assert.Equal(10.0, stats.MaxIntervalMs, 6);
        Assert.Equal(0.0, stats.SlowFramePercent, 6);
        Assert.True(stats.Passes);
    }

    [Fact]
    public void Steady_25_fps_fails()
    {
        var stats = FrameStats.From(Timeline(Repeat(40, 50)));

        Assert.Equal(25.0, stats.AverageFps, 6);
        Assert.Equal(100.0, stats.SlowFramePercent, 6);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void Two_percent_slow_frames_fail_even_when_the_average_is_high()
    {
        var stats = FrameStats.From(Timeline(Repeat(16, 98).Concat(Repeat(50, 2))));

        Assert.True(stats.AverageFps >= FrameStats.MinAverageFps);
        Assert.Equal(2.0, stats.SlowFramePercent, 6);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void One_percent_slow_frames_still_pass()
    {
        var stats = FrameStats.From(Timeline(Repeat(16, 99).Concat(Repeat(40, 1))));

        Assert.Equal(1.0, stats.SlowFramePercent, 6);
        Assert.True(stats.Passes);
    }

    [Fact]
    public void Average_below_58_fps_fails_without_any_slow_frame()
    {
        var stats = FrameStats.From(Timeline(Repeat(18, 100)));

        Assert.Equal(0.0, stats.SlowFramePercent, 6);
        Assert.True(stats.AverageFps < FrameStats.MinAverageFps);
        Assert.False(stats.Passes);
    }

    [Fact]
    public void P99_is_the_nearest_rank_and_max_is_the_longest_interval()
    {
        var stats = FrameStats.From(Timeline(Enumerable.Range(1, 100).Select(value => (double)value)));

        Assert.Equal(99.0, stats.P99IntervalMs, 6);
        Assert.Equal(100.0, stats.MaxIntervalMs, 6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Fewer_than_two_frames_never_pass(int frames)
    {
        var timestamps = Enumerable.Range(0, frames).Select(index => TimeSpan.FromMilliseconds(index * 10.0)).ToList();

        var stats = FrameStats.From(timestamps);

        Assert.Equal(frames, stats.Frames);
        Assert.Equal(0.0, stats.AverageFps, 6);
        Assert.False(stats.Passes);
    }
}
