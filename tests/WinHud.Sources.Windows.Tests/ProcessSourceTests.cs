using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ProcessSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_two_seconds()
    {
        var source = new ProcessSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("processes", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), source.Interval);
    }

    /// <summary>Assert.Contains는 실패하면 목록을 통째로 찍는다. 프로세스 이름이 출력에 남지 않게 Assert.True로 본다.</summary>
    [Fact]
    public void Capture_includes_this_process()
    {
        var snapshot = ProcessSource.Capture(TimeProvider.System);

        Assert.True(snapshot.Items.Any(sample => sample.Id == Environment.ProcessId));
    }

    [Fact]
    public async Task Lists_at_most_five_processes_busiest_first()
    {
        var store = new SnapshotStore();
        var source = new ProcessSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Processes, out var reading));
        Assert.True(reading.IsOk);
        var usages = reading.Value!.Select(usage => usage.CpuPercent).ToArray();
        Assert.InRange(usages.Length, 1, ProcessCpu.TopCount);
        Assert.All(usages, usage => Assert.InRange(usage, 0.0, 100.0));
        Assert.Equal(usages.OrderByDescending(usage => usage), usages);
    }
}
