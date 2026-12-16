using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Display;

public class MetricHistoryTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(9));

    private readonly SnapshotStore _store = new();
    private readonly MetricHistory _history = new();

    private void PublishCpu(double percent) =>
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(percent, Start));

    private void RecordCpu(double percent, int second)
    {
        PublishCpu(percent);
        _history.Record(_store, Start.AddSeconds(second));
    }

    private double? Newest(HistorySeries series) => _history.Values(series)[^1];

    [Fact]
    public void A_new_history_holds_two_minutes_of_gaps_for_every_series()
    {
        Assert.Equal(120, MetricHistory.Capacity);
        foreach (var series in Enum.GetValues<HistorySeries>())
        {
            var values = _history.Values(series);
            Assert.Equal(120, values.Count);
            Assert.All(values, value => Assert.Null(value));
        }
    }

    [Fact]
    public void Each_record_adds_the_current_values_at_the_newest_end()
    {
        RecordCpu(10, 0);
        RecordCpu(20, 1);

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(120, values.Count);
        Assert.Equal(10, values[^2]);
        Assert.Equal(20, values[^1]);
        Assert.Null(values[^3]);
    }

    [Fact]
    public void Every_series_reads_its_own_item()
    {
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(11, Start));
        _store.Publish(MetricKeys.Gpu, MetricReading<GpuUsage>.Ok(new GpuUsage("GPU", 22, 1, 4), Start));
        _store.Publish(MetricKeys.Memory, MetricReading<MemoryUsage>.Ok(new MemoryUsage(16, 4), Start));
        _store.Publish(MetricKeys.Network, MetricReading<NetworkState>.Ok(new NetworkState(true, "Ethernet", "192.0.2.10", 3000, 400), Start));

        _history.Record(_store, Start);

        Assert.Equal(11, Newest(HistorySeries.Cpu));
        Assert.Equal(22, Newest(HistorySeries.Gpu));
        Assert.Equal(25, Newest(HistorySeries.Memory));
        Assert.Equal(3000, Newest(HistorySeries.NetworkDown));
        Assert.Equal(400, Newest(HistorySeries.NetworkUp));
    }

    [Fact]
    public void Values_older_than_two_minutes_are_dropped_first()
    {
        for (var second = 0; second <= 120; second++)
        {
            RecordCpu(second, second);
        }

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(120, values.Count);
        Assert.Equal(1, values[0]);
        Assert.Equal(120, values[^1]);
    }

    [Fact]
    public void A_missing_failed_or_unusable_value_leaves_a_gap()
    {
        _store.Publish(MetricKeys.Gpu, MetricReading<GpuUsage>.Failed(Start));
        _store.Publish(MetricKeys.Memory, MetricReading<MemoryUsage>.Unsupported(Start));
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(double.NaN, Start));
        _store.Publish(MetricKeys.Network, MetricReading<NetworkState>.Ok(NetworkState.Disconnected, Start));

        _history.Record(_store, Start);

        foreach (var series in Enum.GetValues<HistorySeries>())
        {
            Assert.Null(Newest(series));
        }
    }

    [Fact]
    public void A_failure_after_a_good_value_leaves_a_gap()
    {
        RecordCpu(40, 0);
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Failed(Start.AddSeconds(1)));
        _history.Record(_store, Start.AddSeconds(1));

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(40, values[^2]);
        Assert.Null(values[^1]);
    }

    [Fact]
    public void Seconds_without_a_record_become_gaps()
    {
        RecordCpu(10, 0);
        RecordCpu(20, 5);

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(20, values[^1]);
        Assert.All(values.Skip(115).Take(4), value => Assert.Null(value));
        Assert.Equal(10, values[^6]);
    }

    [Fact]
    public void A_pause_longer_than_two_minutes_clears_the_history()
    {
        RecordCpu(10, 0);
        RecordCpu(20, 600);

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(20, values[^1]);
        Assert.All(values.Take(119), value => Assert.Null(value));
    }

    [Fact]
    public void A_second_record_within_the_same_second_is_ignored()
    {
        RecordCpu(10, 0);
        PublishCpu(99);
        _history.Record(_store, Start.AddMilliseconds(400));

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(10, values[^1]);
        Assert.Null(values[^2]);
    }

    [Fact]
    public void A_record_that_is_late_by_less_than_half_a_second_adds_one_slot()
    {
        RecordCpu(10, 0);
        PublishCpu(20);
        _history.Record(_store, Start.AddMilliseconds(1400));

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(20, values[^1]);
        Assert.Equal(10, values[^2]);
    }

    [Fact]
    public void While_the_overlay_is_hidden_gaps_are_recorded_even_if_old_values_remain()
    {
        RecordCpu(10, 0);

        // 숨으면 읽기를 멈추므로 저장소에는 마지막 값이 그대로 남는다.
        _history.RecordGap(Start.AddSeconds(1));
        _history.RecordGap(Start.AddSeconds(2));
        _history.Record(_store, Start.AddSeconds(3));

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(10, values[^4]);
        Assert.Null(values[^3]);
        Assert.Null(values[^2]);
        Assert.Equal(10, values[^1]);
    }

    [Fact]
    public void The_history_continues_when_the_collection_is_rebuilt()
    {
        RecordCpu(10, 0);

        // 설정이 바뀌어 수집 한 벌을 다시 만들어도 기록은 앱이 쥐고 있으므로 이어진다.
        var rebuilt = new SnapshotStore();
        rebuilt.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(30, Start.AddSeconds(1)));
        _history.Record(rebuilt, Start.AddSeconds(1));

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(10, values[^2]);
        Assert.Equal(30, values[^1]);
    }

    [Fact]
    public void A_clock_that_moves_backwards_starts_counting_from_the_new_time()
    {
        RecordCpu(10, 10);
        RecordCpu(20, 0);
        RecordCpu(30, 1);

        var values = _history.Values(HistorySeries.Cpu);
        Assert.Equal(10, values[^3]);
        Assert.Equal(20, values[^2]);
        Assert.Equal(30, values[^1]);
    }
}
