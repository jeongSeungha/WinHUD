using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class MemorySourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        var source = new MemorySource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("memory", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Reads_total_and_used_physical_memory()
    {
        var store = new SnapshotStore();
        var source = new MemorySource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Memory, out var reading));
        Assert.True(reading.IsOk);
        var memory = reading.Value!;
        Assert.True(memory.TotalBytes > 0);
        Assert.InRange(memory.UsedBytes, 1UL, memory.TotalBytes);
    }
}
