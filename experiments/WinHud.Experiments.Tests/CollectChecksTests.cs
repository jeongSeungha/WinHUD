using WinHud.Core.Metrics;
using WinHud.Experiments.CollectProbe;

namespace WinHud.Experiments.Tests;

public class CollectChecksTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    private static readonly CollectValues Good = new(
        12.0,
        new[] { 10.0, 20.0, 30.0, 40.0 },
        new MemoryUsage(32 * GiB, 8 * GiB),
        new GpuUsage("Test Card", 7.0, 2 * GiB, 12 * GiB),
        new[] { new DiskUsage("C:", 1000, 250) },
        new NetworkState(true, "Ethernet", "10.0.0.2", 0, 0),
        4.0,
        new[] { new ProcessUsage(1, "a", 1.0) },
        ActiveWindow.None,
        MediaInfo.None);

    [Fact]
    public void A_complete_set_of_values_has_no_problems()
    {
        Assert.Empty(CollectChecks.Problems(Good, 4));
    }

    [Fact]
    public void Every_missing_value_is_reported()
    {
        var problems = CollectChecks.Problems(CollectValues.Empty, 4);

        Assert.Equal(10, problems.Count);
        Assert.All(problems, problem => Assert.EndsWith("no value", problem));
    }

    [Fact]
    public void Core_count_must_match_the_processor_count()
    {
        var problem = Assert.Single(CollectChecks.Problems(Good, 16));

        Assert.Equal("cpu.cores: 4 values for 16 processors", problem);
    }

    [Fact]
    public void A_card_without_a_memory_size_is_a_problem()
    {
        var values = Good with { Gpu = new GpuUsage("Test Card", 7.0, 0, 0) };

        Assert.StartsWith("gpu:", Assert.Single(CollectChecks.Problems(values, 4)));
    }

    [Fact]
    public void A_disconnected_network_is_a_problem()
    {
        var values = Good with { Network = NetworkState.Disconnected };

        Assert.Equal("network: not connected", Assert.Single(CollectChecks.Problems(values, 4)));
    }

    [Fact]
    public void Memory_used_above_total_is_a_problem()
    {
        var values = Good with { Memory = new MemoryUsage(8 * GiB, 32 * GiB) };

        Assert.StartsWith("memory:", Assert.Single(CollectChecks.Problems(values, 4)));
    }
}
