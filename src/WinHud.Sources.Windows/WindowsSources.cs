using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>일반 권한 수집기 열 개를 만들어 묶음으로 준다. 받은 쪽이 All을 PollScheduler에 넘긴다.</summary>
public sealed class WindowsSources : IDisposable
{
    public WindowsSources(SnapshotStore store, TimeProvider time, string pingHost)
    {
        All = new IMetricSource[]
        {
            new CpuTotalSource(store, time),
            new CpuCoresSource(store, time),
            new MemorySource(store, time),
            new GpuSource(store, time),
            new DiskSource(store, time),
            new NetworkSource(store, time),
            new PingSource(pingHost, store, time),
            new ProcessSource(store, time),
            new ActiveWindowSource(store, time),
            new MediaSource(store, time),
        };
    }

    public IReadOnlyList<IMetricSource> All { get; }

    public void Dispose()
    {
        foreach (var source in All)
        {
            (source as IDisposable)?.Dispose();
        }
    }
}
