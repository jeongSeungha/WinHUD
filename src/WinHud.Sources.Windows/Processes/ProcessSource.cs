using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>CPU를 많이 쓰는 프로세스 다섯 개를 읽는다.</summary>
public sealed class ProcessSource : MetricSource<IReadOnlyList<ProcessUsage>>
{
    private readonly SamplePair<ProcessSnapshot> _samples;
    private readonly TimeProvider _time;

    public ProcessSource(SnapshotStore store, TimeProvider time)
        : base(MetricKeys.Processes, TimeSpan.FromSeconds(2), store, time)
    {
        _time = time;
        var list = new SystemProcessList();
        _samples = new SamplePair<ProcessSnapshot>(() => Capture(list, time), time);
    }

    /// <summary>
    /// 지금 떠 있는 프로세스의 누적 CPU 시간을 Windows의 전체 프로세스 목록에서 읽는다.
    /// 프로세스를 열지 않으므로 권한 때문에 빠지는 프로세스가 없다.
    /// </summary>
    internal static ProcessSnapshot Capture(SystemProcessList list, TimeProvider time) =>
        new(time.GetTimestamp(), list.Read());

    protected override async Task<IReadOnlyList<ProcessUsage>> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        var elapsed = _time.GetElapsedTime(previous.Stamp, current.Stamp);
        return ProcessCpu.Top(previous.Items, current.Items, elapsed, Environment.ProcessorCount);
    }
}
