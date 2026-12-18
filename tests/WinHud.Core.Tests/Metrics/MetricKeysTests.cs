using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricKeysTests
{
    [Fact]
    public void Key_names_are_distinct()
    {
        var names = new[]
        {
            MetricKeys.CpuTotal.Name,
            MetricKeys.CpuCores.Name,
            MetricKeys.Memory.Name,
            MetricKeys.Gpu.Name,
            MetricKeys.Disks.Name,
            MetricKeys.Network.Name,
            MetricKeys.Ping.Name,
            MetricKeys.Processes.Name,
            MetricKeys.ActiveWindow.Name,
            MetricKeys.Media.Name,
            MetricKeys.Sensors.Name,
            MetricKeys.Agenda.Name,
            MetricKeys.Weather.Name,
        };

        Assert.Equal(13, names.Distinct().Count());
    }

    [Fact]
    public void A_value_published_under_a_key_is_read_back_with_its_type()
    {
        var store = new SnapshotStore();
        var time = new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

        store.Publish(MetricKeys.CpuCores, MetricReading<IReadOnlyList<double>>.Ok(new[] { 10.0, 20.0 }, time));

        Assert.True(store.TryGetLatest(MetricKeys.CpuCores, out var reading));
        Assert.Equal(new[] { 10.0, 20.0 }, reading.Value!);
    }
}
