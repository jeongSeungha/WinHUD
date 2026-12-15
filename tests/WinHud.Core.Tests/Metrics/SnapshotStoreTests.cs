using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class SnapshotStoreTests
{
    private static readonly MetricKey<double> Cpu = new("cpu.total");
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static MetricReading<double> At(int second, double value) =>
        MetricReading<double>.Ok(value, Start.AddSeconds(second));

    [Fact]
    public void Latest_is_missing_before_anything_is_published()
    {
        var store = new SnapshotStore();

        Assert.False(store.TryGetLatest(Cpu, out _));
        Assert.Empty(store.History(Cpu));
    }

    [Fact]
    public void Latest_returns_the_most_recent_reading()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, At(1, 20));

        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(At(1, 20), latest);
    }

    [Fact]
    public void History_is_ordered_oldest_first()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, At(1, 20));
        store.Publish(Cpu, At(2, 30));

        Assert.Equal(new List<double> { 10, 20, 30 }, store.History(Cpu).Select(r => r.Value).ToList());
    }

    [Fact]
    public void History_keeps_only_the_latest_120_readings()
    {
        var store = new SnapshotStore();
        for (var i = 0; i < SnapshotStore.HistoryCapacity + 5; i++)
        {
            store.Publish(Cpu, At(i, i));
        }

        var history = store.History(Cpu);
        Assert.Equal(120, history.Count);
        Assert.Equal(At(5, 5), history[0]);
        Assert.Equal(At(124, 124), history[^1]);
    }

    [Fact]
    public void Failed_readings_are_kept_in_history()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        store.Publish(Cpu, MetricReading<double>.Failed(Start.AddSeconds(1)));

        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
        Assert.Equal(2, store.History(Cpu).Count);
    }

    [Fact]
    public void Last_ok_is_missing_until_a_reading_succeeds()
    {
        var store = new SnapshotStore();
        Assert.False(store.TryGetLastOk(Cpu, out _));

        store.Publish(Cpu, MetricReading<double>.Failed(Start));

        Assert.False(store.TryGetLastOk(Cpu, out _));
    }

    [Fact]
    public void Last_ok_survives_any_number_of_later_failures()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        for (var i = 1; i <= SnapshotStore.HistoryCapacity + 5; i++)
        {
            store.Publish(Cpu, MetricReading<double>.Failed(Start.AddSeconds(i)));
        }

        Assert.True(store.TryGetLastOk(Cpu, out var lastOk));
        Assert.Equal(At(0, 10), lastOk);
        Assert.True(store.TryGetLatest(Cpu, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
    }

    [Fact]
    public void Changed_is_raised_with_the_metric_name()
    {
        var store = new SnapshotStore();
        var names = new List<string>();
        store.Changed += names.Add;

        store.Publish(Cpu, At(0, 10));

        Assert.Equal(new List<string> { "cpu.total" }, names);
    }

    [Fact]
    public void Reusing_a_name_with_another_value_type_is_rejected()
    {
        var store = new SnapshotStore();
        store.Publish(Cpu, At(0, 10));
        var clash = new MetricKey<string>("cpu.total");

        Assert.Throws<InvalidOperationException>(
            () => store.Publish(clash, MetricReading<string>.Ok("x", Start)));
    }
}
