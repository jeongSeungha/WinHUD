using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>그래픽카드의 사용률과 전용 메모리를 읽는다. 어댑터가 여럿이면 GpuAdapterPicker가 고른 하나만 읽는다.</summary>
public sealed class GpuSource : MetricSource<GpuUsage>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _engines;
    private GpuAdapter? _adapter;

    public GpuSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Gpu, TimeSpan.FromSeconds(1), store, time)
    {
        _engines = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(GpuCounterNames.EngineCategory, GpuCounterNames.UtilizationCounter), time);
    }

    protected override async Task<GpuUsage> ReadAsync(CancellationToken cancellationToken)
    {
        var adapter = _adapter ??= GpuAdapterPicker.Pick(DxgiAdapters.List())
            ?? throw new NotSupportedException("No hardware graphics adapter was found.");

        var (previous, current) = await _engines.NextAsync(cancellationToken).ConfigureAwait(false);
        if (!GpuLoad.HasEngines(current.Keys, adapter.Luid))
        {
            // 드라이버가 다시 떠서 어댑터 번호가 바뀐 경우다. 다음 번에 어댑터를 다시 찾는다.
            _adapter = null;
            throw new InvalidOperationException("The graphics adapter has no engine counters.");
        }

        var usage = GpuLoad.Busiest(CounterReader.Rates(previous, current), adapter.Luid);
        var memory = CounterReader.RawValues(
            CounterReader.Read(GpuCounterNames.MemoryCategory, GpuCounterNames.DedicatedCounter));
        return new GpuUsage(adapter.Name, usage, GpuLoad.DedicatedBytes(memory, adapter.Luid), adapter.DedicatedBytes);
    }
}
