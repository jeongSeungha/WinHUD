using WinHud.Experiments.Assistant.Measure;

namespace WinHud.Experiments.Assistant.Tests;

public class StatsTests
{
    [Fact]
    public void Median_of_odd_and_even_counts()
    {
        Assert.Equal(2, Stats.Median(new[] { 3.0, 1.0, 2.0 }));
        Assert.Equal(2.5, Stats.Median(new[] { 4.0, 1.0, 2.0, 3.0 }));
        Assert.Equal(0, Stats.Median(Array.Empty<double>()));
    }
}
