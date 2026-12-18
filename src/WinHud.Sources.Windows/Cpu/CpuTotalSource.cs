using System.Diagnostics;
using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>CPU 전체 사용률(%)을 읽는다.</summary>
public sealed class CpuTotalSource : MetricSource<double>
{
    private readonly SamplePair<IReadOnlyDictionary<string, CounterSample>> _samples;

    public CpuTotalSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.CpuTotal, TimeSpan.FromSeconds(1), store, time)
    {
        _samples = new SamplePair<IReadOnlyDictionary<string, CounterSample>>(
            () => CounterReader.Read(CpuInstances.Category, CpuInstances.Counter), time);
    }

    protected override async Task<double> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        return CpuInstances.TotalUsage(CounterReader.Rates(previous, current))
            ?? throw new InvalidOperationException("The processor counters have no total instance.");
    }
}
