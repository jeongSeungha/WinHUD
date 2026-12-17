namespace WinHud.Core.Display;

/// <summary>
/// 그린 프레임의 통계와 판정(06 문서 8절). 평균이 목표에서 2를 뺀 것 이상이고,
/// 간격이 목표 간격의 1.5배를 넘는 프레임이 1% 이하면 통과다. 목표가 60이면 실험 1의 기준(58프레임, 25ms)과 같다.
/// </summary>
public sealed record FrameSummary(int TargetFps, int Frames, double Seconds, double AverageFps, double MaxIntervalMs, double SlowFramePercent)
{
    public const double AverageSlack = 2;

    public const double MaxSlowFramePercent = 1;

    public bool Passes => Frames >= 2 && AverageFps >= TargetFps - AverageSlack && SlowFramePercent <= MaxSlowFramePercent;
}

/// <summary>
/// 프레임을 그릴 때마다 그 시각을 받아 통계를 쌓는다. 시각을 모아 두지 않아서 오래 열어 두어도 메모리가 늘지 않는다.
/// 처음 3초는 창을 띄우고 등장 효과를 돌리는 때라서 뺀다.
/// </summary>
public sealed class FrameStats
{
    /// <summary>성능 목표(개요 8절).</summary>
    public const int GoalFps = 60;

    public static readonly TimeSpan Warmup = TimeSpan.FromSeconds(3);

    private readonly double _slowIntervalMs;
    private TimeSpan? _opened;
    private TimeSpan _first;
    private TimeSpan _last;
    private int _frames;
    private int _slow;
    private double _maxIntervalMs;

    public FrameStats(int targetFps)
    {
        TargetFps = Math.Max(1, targetFps);
        _slowIntervalMs = SlowIntervalMs(TargetFps);
    }

    public int TargetFps { get; }

    /// <summary>판정의 목표. 60과 상한 가운데 작은 쪽이다. 상한이 없으면 60이다.</summary>
    public static int TargetFor(int? maxFps) => maxFps is { } cap ? Math.Min(GoalFps, Math.Max(1, cap)) : GoalFps;

    /// <summary>이보다 긴 간격은 느린 프레임으로 센다. 목표 간격의 1.5배다.</summary>
    public static double SlowIntervalMs(int targetFps) => 1.5 * 1000 / targetFps;

    /// <summary>프레임을 그렸다. time은 FramePacer에 준 것과 같은 시각이다.</summary>
    public void Add(TimeSpan time)
    {
        _opened ??= time;
        if (time - _opened.Value < Warmup)
        {
            return;
        }

        if (_frames == 0)
        {
            _first = time;
            _last = time;
            _frames = 1;
            return;
        }

        var interval = (time - _last).TotalMilliseconds;
        if (interval <= 0)
        {
            return;
        }

        _frames++;
        _last = time;
        _maxIntervalMs = Math.Max(_maxIntervalMs, interval);
        if (interval > _slowIntervalMs)
        {
            _slow++;
        }
    }

    public FrameSummary Summarize()
    {
        if (_frames < 2)
        {
            return new FrameSummary(TargetFps, _frames, 0, 0, 0, 0);
        }

        var intervals = _frames - 1;
        var seconds = (_last - _first).TotalSeconds;
        return new FrameSummary(TargetFps, _frames, seconds, intervals / seconds, _maxIntervalMs, 100.0 * _slow / intervals);
    }
}
