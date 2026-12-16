using System.Diagnostics;

namespace WinHud.Sources.Windows.Tests;

public class CounterReaderTests
{
    /// <summary>계산 없이 값 그대로 쓰는 종류의 카운터 값.</summary>
    private static CounterSample Raw(long value) =>
        new(value, 0, 0, 1000, 1, 1, PerformanceCounterType.NumberOfItems64);

    [Fact]
    public void Rates_cover_only_instances_present_in_both_readings()
    {
        var previous = new Dictionary<string, CounterSample> { ["a"] = Raw(3), ["gone"] = Raw(1) };
        var current = new Dictionary<string, CounterSample> { ["a"] = Raw(7), ["new"] = Raw(9) };

        var rates = CounterReader.Rates(previous, current);

        Assert.Single(rates);
        Assert.Equal(7.0, rates["a"]);
    }

    [Fact]
    public void Raw_values_keep_instance_names()
    {
        var samples = new Dictionary<string, CounterSample> { ["a"] = Raw(3), ["b"] = Raw(5) };

        var values = CounterReader.RawValues(samples);

        Assert.Equal(3L, values["a"]);
        Assert.Equal(5L, values["b"]);
    }

    [Fact]
    public void Reads_the_processor_category_with_a_total_and_cores()
    {
        var samples = CounterReader.Read(CpuInstances.Category, CpuInstances.Counter);

        Assert.Contains(CpuInstances.Total, samples.Keys);
        Assert.Contains(samples.Keys, name => CpuInstances.TryParseCore(name, out _, out _));
    }

    [Fact]
    public void A_missing_category_is_reported()
    {
        Assert.Throws<InvalidOperationException>(() => CounterReader.Read("WinHUD No Such Category", "Nothing"));
    }
}
