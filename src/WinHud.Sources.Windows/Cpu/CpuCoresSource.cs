using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>논리 프로세서별 사용률(%)을 번호 순으로 읽는다.</summary>
public sealed class CpuCoresSource : MetricSource<IReadOnlyList<double>>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _samples;

    public CpuCoresSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.CpuCores, TimeSpan.FromSeconds(1), store, time)
    {
        _samples = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(CpuInstances.Category, CpuInstances.Counter), time);
    }

    protected override async Task<IReadOnlyList<double>> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        var cores = CpuInstances.CoreUsages(CounterReader.Rates(previous, current));
        if (cores.Count == 0)
        {
            throw new InvalidOperationException("The processor counters have no core instances.");
        }

        return cores;
    }
}
