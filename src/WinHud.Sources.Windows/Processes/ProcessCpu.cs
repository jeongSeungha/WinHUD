using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows;

/// <summary>프로세스 하나의 누적 CPU 시간.</summary>
internal readonly record struct ProcessSample(int Id, string Name, TimeSpan CpuTime);

/// <summary>한 시점의 프로세스 목록. Stamp는 읽은 때의 TimeProvider 타임스탬프다.</summary>
internal sealed record ProcessSnapshot(long Stamp, IReadOnlyList<ProcessSample> Items);

internal static class ProcessCpu
{
    public const int TopCount = 5;

    /// <summary>
    /// 두 번 읽은 CPU 시간의 차이로 사용률을 내고 높은 순으로 다섯 개를 고른다. 모든 코어를 합친 전체를 100으로 본다.
    /// 직전에 없던 번호거나 CPU 시간이 줄어든 프로세스는 새로 뜬 것이므로 이번에는 빼고 다음 번부터 센다.
    /// </summary>
    public static IReadOnlyList<ProcessUsage> Top(
        IReadOnlyList<ProcessSample> previous,
        IReadOnlyList<ProcessSample> current,
        TimeSpan elapsed,
        int processorCount)
    {
        if (elapsed <= TimeSpan.Zero || processorCount <= 0)
        {
            return Array.Empty<ProcessUsage>();
        }

        var before = new Dictionary<int, TimeSpan>(previous.Count);
        foreach (var sample in previous)
        {
            before[sample.Id] = sample.CpuTime;
        }

        var capacity = elapsed.TotalSeconds * processorCount;
        var usages = new List<ProcessUsage>();
        foreach (var sample in current)
        {
            if (before.TryGetValue(sample.Id, out var earlier) && sample.CpuTime >= earlier)
            {
                var percent = (sample.CpuTime - earlier).TotalSeconds / capacity * 100.0;
                usages.Add(new ProcessUsage(sample.Id, sample.Name, Percent.Clamp(percent)));
            }
        }

        return usages
            .OrderByDescending(usage => usage.CpuPercent)
            .ThenBy(usage => usage.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(usage => usage.Id)
            .Take(TopCount)
            .ToList();
    }
}
