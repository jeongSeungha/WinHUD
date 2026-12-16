using WinHud.Core.Metrics;

namespace WinHud.Experiments.CollectProbe;

/// <summary>저장소에서 꺼낸 항목별 최신 값. 읽지 못한 항목은 null이다.</summary>
public sealed record CollectValues(
    double? CpuTotal,
    IReadOnlyList<double>? CpuCores,
    MemoryUsage? Memory,
    GpuUsage? Gpu,
    IReadOnlyList<DiskUsage>? Disks,
    NetworkState? Network,
    double? Ping,
    IReadOnlyList<ProcessUsage>? Processes,
    ActiveWindow? ActiveWindow,
    MediaInfo? Media)
{
    public static CollectValues Empty { get; } = new(null, null, null, null, null, null, null, null, null, null);

    public static CollectValues From(SnapshotStore store) => new(
        Number(store, MetricKeys.CpuTotal),
        Item(store, MetricKeys.CpuCores),
        Item(store, MetricKeys.Memory),
        Item(store, MetricKeys.Gpu),
        Item(store, MetricKeys.Disks),
        Item(store, MetricKeys.Network),
        Number(store, MetricKeys.Ping),
        Item(store, MetricKeys.Processes),
        Item(store, MetricKeys.ActiveWindow),
        Item(store, MetricKeys.Media));

    private static double? Number(SnapshotStore store, MetricKey<double> key) =>
        store.TryGetLatest(key, out var reading) && reading.IsOk ? reading.Value : null;

    private static T? Item<T>(SnapshotStore store, MetricKey<T> key)
        where T : class =>
        store.TryGetLatest(key, out var reading) && reading.IsOk ? reading.Value : null;
}
