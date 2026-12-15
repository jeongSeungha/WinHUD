namespace WinHud.Experiments.RenderProbe;

/// <summary>프레임이 그려진 시각의 목록에서 뽑은 통계와 "60프레임 유지" 판정.</summary>
public sealed record FrameStats(
    int Frames,
    double Seconds,
    double AverageFps,
    double P99IntervalMs,
    double MaxIntervalMs,
    double SlowFramePercent)
{
    /// <summary>이보다 긴 프레임은 느린 프레임으로 센다. 60프레임 간격(16.7ms)의 1.5배다.</summary>
    public const double SlowIntervalMs = 25.0;

    public const double MinAverageFps = 58.0;

    public const double MaxSlowFramePercent = 1.0;

    public bool Passes => Frames >= 2 && AverageFps >= MinAverageFps && SlowFramePercent <= MaxSlowFramePercent;

    public static FrameStats From(IReadOnlyList<TimeSpan> timestamps)
    {
        if (timestamps.Count < 2)
        {
            return new FrameStats(timestamps.Count, 0, 0, 0, 0, 0);
        }

        var intervals = new double[timestamps.Count - 1];
        for (var i = 1; i < timestamps.Count; i++)
        {
            intervals[i - 1] = (timestamps[i] - timestamps[i - 1]).TotalMilliseconds;
        }

        var seconds = (timestamps[^1] - timestamps[0]).TotalSeconds;
        var sorted = intervals.OrderBy(value => value).ToArray();
        // 99번째 백분위(최근접 순위): 순위는 개수의 99%를 올림한 값이다.
        var p99 = sorted[(sorted.Length * 99 + 99) / 100 - 1];
        var slow = intervals.Count(value => value > SlowIntervalMs);

        return new FrameStats(
            timestamps.Count,
            seconds,
            seconds > 0 ? intervals.Length / seconds : 0,
            p99,
            sorted[^1],
            100.0 * slow / intervals.Length);
    }
}
