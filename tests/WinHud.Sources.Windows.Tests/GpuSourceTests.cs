using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class GpuSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        var source = new GpuSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("gpu", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    /// <summary>그래픽카드가 있는 PC에서는 값을 읽고, 없는 자동 빌드 기계에서는 지원하지 않는다고 알린다.</summary>
    [Fact]
    public async Task Reads_the_card_or_reports_that_there_is_none()
    {
        var store = new SnapshotStore();
        var source = new GpuSource(store, TimeProvider.System);

        var error = await Record.ExceptionAsync(() => source.PollAsync(CancellationToken.None));

        if (error is null)
        {
            Assert.True(store.TryGetLatest(MetricKeys.Gpu, out var reading));
            var gpu = reading.Value!;
            Assert.False(string.IsNullOrWhiteSpace(gpu.Name));
            Assert.InRange(gpu.UsagePercent, 0.0, 100.0);
            Assert.True(gpu.VramTotalBytes > 0);
        }
        else
        {
            Assert.IsType<NotSupportedException>(error);
        }
    }
}
