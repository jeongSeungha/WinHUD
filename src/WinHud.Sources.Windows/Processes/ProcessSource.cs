using System.ComponentModel;
using System.Diagnostics;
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
        _samples = new SamplePair<ProcessSnapshot>(() => Capture(time), time);
    }

    /// <summary>지금 떠 있는 프로세스의 누적 CPU 시간을 읽는다. 읽을 수 없는 프로세스는 건너뛴다.</summary>
    internal static ProcessSnapshot Capture(TimeProvider time)
    {
        var items = new List<ProcessSample>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    items.Add(new ProcessSample(process.Id, process.ProcessName, process.TotalProcessorTime));
                }
                catch (Win32Exception)
                {
                    // 접근이 거부된 프로세스(시스템 프로세스 등).
                }
                catch (InvalidOperationException)
                {
                    // 목록을 받은 뒤에 끝난 프로세스.
                }
                catch (NotSupportedException)
                {
                }
            }
        }

        return new ProcessSnapshot(time.GetTimestamp(), items);
    }

    protected override async Task<IReadOnlyList<ProcessUsage>> ReadAsync(CancellationToken cancellationToken)
    {
        var (previous, current) = await _samples.NextAsync(cancellationToken).ConfigureAwait(false);
        var elapsed = _time.GetElapsedTime(previous.Stamp, current.Stamp);
        return ProcessCpu.Top(previous.Items, current.Items, elapsed, Environment.ProcessorCount);
    }
}
