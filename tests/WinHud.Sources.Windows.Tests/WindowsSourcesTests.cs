using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class WindowsSourcesTests
{
    [Fact]
    public void Contains_every_collector_once()
    {
        using var sources = new WindowsSources(new SnapshotStore(), TimeProvider.System, "127.0.0.1");

        var names = sources.All.Select(source => source.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(
            new[] { "activeWindow", "cpu.cores", "cpu.total", "disks", "gpu", "media", "memory", "network", "ping", "processes" },
            names);
    }

    [Fact]
    public async Task Sources_run_under_the_scheduler()
    {
        var store = new SnapshotStore();
        using var sources = new WindowsSources(store, TimeProvider.System, "127.0.0.1");
        var scheduler = new PollScheduler(sources.All, TimeProvider.System);

        using (scheduler.Subscribe(MetricKeys.Memory.Name))
        {
            await scheduler.TickAsync();
        }

        Assert.True(store.TryGetLatest(MetricKeys.Memory, out var reading));
        Assert.True(reading.IsOk);
    }
}
