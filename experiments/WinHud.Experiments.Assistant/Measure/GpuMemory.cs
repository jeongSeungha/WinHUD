using System.Diagnostics;

namespace WinHud.Experiments.Assistant.Measure;

/// <summary>
/// 이 프로세스가 쓰는 전용 그래픽 메모리. Windows 성능 카운터 "GPU Process Memory"의 "Dedicated Usage"를
/// pid_{프로세스 번호}_로 시작하는 인스턴스끼리 더한다. 관리자 권한이 필요 없다.
/// </summary>
internal static class GpuMemory
{
    public static long CurrentProcess()
    {
        var values = new List<KeyValuePair<string, long>>();
        var data = new PerformanceCounterCategory("GPU Process Memory").ReadCategory();
        if (data["Dedicated Usage"] is { } instances)
        {
            foreach (InstanceData instance in instances.Values)
            {
                values.Add(new KeyValuePair<string, long>(instance.InstanceName, instance.RawValue));
            }
        }

        return SumForProcess(values, Environment.ProcessId);
    }

    public static long SumForProcess(IEnumerable<KeyValuePair<string, long>> instances, int processId)
    {
        var prefix = $"pid_{processId}_";
        return instances.Where(i => i.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Sum(i => i.Value);
    }

    public static double Mb(long bytes) => bytes / 1024.0 / 1024.0;
}
