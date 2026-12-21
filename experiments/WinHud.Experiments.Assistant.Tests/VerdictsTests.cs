using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant.Tests;

public class VerdictsTests
{
    private const long Gb = 1024L * 1024 * 1024;
    private const long Mb = 1024L * 1024;
    private const long ModelBytes = 6_975_879_296;

    [Fact]
    public void Three_good_cycles_pass_experiment_one()
    {
        var cycle = new LoadCycle(Before: 100 * Mb, Loaded: 8 * Gb, Unloaded: 300 * Mb, LoadSeconds: 12);

        Assert.True(Verdicts.Experiment1(new[] { cycle, cycle, cycle }, ModelBytes));
    }

    [Theory]
    [InlineData(100, 5_000, 300, 12)]
    [InlineData(100, 11_000, 300, 12)]
    [InlineData(100, 8_000, 700, 12)]
    [InlineData(100, 8_000, 300, 31)]
    public void One_bad_number_fails_experiment_one(long beforeMb, long loadedMb, long unloadedMb, double seconds)
    {
        var good = new LoadCycle(100 * Mb, 8 * Gb, 300 * Mb, 12);
        var bad = new LoadCycle(beforeMb * Mb, loadedMb * Mb, unloadedMb * Mb, seconds);

        Assert.False(Verdicts.Experiment1(new[] { good, good, bad }, ModelBytes));
    }

    [Theory]
    [InlineData(54, 54, "fixed")]
    [InlineData(60, 53, "native")]
    [InlineData(53, 60, "fixed")]
    [InlineData(53, 53, "none")]
    public void The_fixed_format_is_preferred_when_it_passes(int native, int fixedCount, string expected)
    {
        Assert.Equal(expected, Verdicts.RecommendedFormat(native, fixedCount));
        Assert.Equal(expected != "none", Verdicts.Experiment2(native, fixedCount));
    }

    [Fact]
    public void Timing_and_korean_thresholds()
    {
        Assert.True(Verdicts.Experiment3Timing(2.0, 20));
        Assert.False(Verdicts.Experiment3Timing(2.1, 30));
        Assert.False(Verdicts.Experiment3Timing(1.0, 19.9));
        Assert.True(Verdicts.Korean(8));
        Assert.False(Verdicts.Korean(7));
    }

    [Fact]
    public void Tally_lists_reasons_in_order()
    {
        var tally = new Tally();
        tally.Add("missingValue");
        tally.Add("unexpectedTool");
        tally.Add("missingValue");

        Assert.Equal("missingValue=2, unexpectedTool=1", tally.ToString());
        Assert.Equal("none", new Tally().ToString());
    }
}
