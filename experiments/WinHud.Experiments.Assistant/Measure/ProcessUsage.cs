using System.Diagnostics;

namespace WinHud.Experiments.Assistant.Measure;

internal readonly record struct UsageSample(double CpuPercent, long WorkingSetBytes, long VramBytes);

/// <summary>일 하나를 하는 동안 이 프로세스의 CPU 사용률(모든 코어 기준), 작업 집합, 그래픽 메모리.</summary>
internal static class ProcessUsage
{
    public static async Task<UsageSample> MeasureAsync(Func<Task> work)
    {
        using var process = Process.GetCurrentProcess();
        var cpuBefore = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        await work();
        clock.Stop();
        process.Refresh();
        var cpu = CpuPercent((process.TotalProcessorTime - cpuBefore).TotalMilliseconds, clock.Elapsed.TotalMilliseconds, Environment.ProcessorCount);
        return new UsageSample(cpu, process.WorkingSet64, GpuMemory.CurrentProcess());
    }

    public static double CpuPercent(double cpuMs, double wallMs, int cores) =>
        wallMs <= 0 ? 0 : cpuMs / (wallMs * cores) * 100;
}
