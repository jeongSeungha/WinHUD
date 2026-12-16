namespace WinHud.Sources.Windows.Tests;

public class CpuInstancesTests
{
    [Theory]
    [InlineData("0,0", true, 0, 0)]
    [InlineData("0,15", true, 0, 15)]
    [InlineData("1,3", true, 1, 3)]
    [InlineData("_Total", false, 0, 0)]
    [InlineData("0,_Total", false, 0, 0)]
    [InlineData("", false, 0, 0)]
    [InlineData(",3", false, 0, 0)]
    public void Core_instances_are_group_and_number(string instance, bool isCore, int group, int index)
    {
        var parsed = CpuInstances.TryParseCore(instance, out var actualGroup, out var actualIndex);

        Assert.Equal(isCore, parsed);
        if (isCore)
        {
            Assert.Equal(group, actualGroup);
            Assert.Equal(index, actualIndex);
        }
    }

    [Fact]
    public void Total_usage_reads_the_total_instance_and_caps_it()
    {
        var rates = new Dictionary<string, double> { ["_Total"] = 104.2, ["0,0"] = 50.0 };

        Assert.Equal(100.0, CpuInstances.TotalUsage(rates));
    }

    [Fact]
    public void Total_usage_is_missing_without_a_total_instance()
    {
        var rates = new Dictionary<string, double> { ["0,0"] = 50.0 };

        Assert.Null(CpuInstances.TotalUsage(rates));
    }

    [Fact]
    public void Core_usages_are_ordered_by_group_then_number_and_skip_totals()
    {
        var rates = new Dictionary<string, double>
        {
            ["0,10"] = 10.0,
            ["0,2"] = 2.0,
            ["1,0"] = 30.0,
            ["0,_Total"] = 99.0,
            ["_Total"] = 99.0,
            ["0,0"] = 0.5,
        };

        Assert.Equal(new[] { 0.5, 2.0, 10.0, 30.0 }, CpuInstances.CoreUsages(rates));
    }
}
