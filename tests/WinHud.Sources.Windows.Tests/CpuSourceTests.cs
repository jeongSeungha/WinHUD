using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class CpuSourceTests
{
    [Fact]
    public void Sources_are_named_after_their_keys_and_poll_every_second()
    {
        var store = new SnapshotStore();
        var total = new CpuTotalSource(store, TimeProvider.System);
        var cores = new CpuCoresSource(store, TimeProvider.System);

        Assert.Equal("cpu.total", total.Name);
        Assert.Equal("cpu.cores", cores.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), total.Interval);
        Assert.Equal(TimeSpan.FromSeconds(1), cores.Interval);
    }

    [Fact]
    public async Task Total_usage_is_a_percentage()
    {
        var store = new SnapshotStore();
        var source = new CpuTotalSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.CpuTotal, out var reading));
        Assert.True(reading.IsOk);
        Assert.InRange(reading.Value, 0.0, 100.0);
    }

    [Fact]
    public async Task Core_usages_cover_every_logical_processor()
    {
        var store = new SnapshotStore();
        var source = new CpuCoresSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.CpuCores, out var reading));
        Assert.True(reading.IsOk);
        var cores = reading.Value!;
        Assert.Equal(Environment.ProcessorCount, cores.Count);
        Assert.All(cores, core => Assert.InRange(core, 0.0, 100.0));
    }
}
