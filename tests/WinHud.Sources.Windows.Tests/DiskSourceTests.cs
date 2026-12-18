using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class DiskSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_thirty_seconds()
    {
        var source = new DiskSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("disks", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(30), source.Interval);
    }

    [Fact]
    public async Task Lists_fixed_drives_with_sizes()
    {
        var store = new SnapshotStore();
        var source = new DiskSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Disks, out var reading));
        Assert.True(reading.IsOk);
        var disks = reading.Value!;
        Assert.NotEmpty(disks);
        Assert.All(disks, disk =>
        {
            Assert.EndsWith(":", disk.Name);
            Assert.True(disk.TotalBytes > 0);
            Assert.InRange(disk.FreeBytes, 0L, disk.TotalBytes);
        });
    }
}
