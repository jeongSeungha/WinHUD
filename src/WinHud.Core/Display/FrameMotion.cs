namespace WinHud.Core.Display;

/// <summary>
/// 값 하나를 0.2초 동안 새 값으로 옮긴다(06 문서 6절 "값의 변화"). 전체 화면 HUD는 프레임 상한을 지키려고
/// 움직이는 값을 프레임마다 직접 계산한다. 시각은 FramePacer에 주는 것과 같은 프레임의 시각이다.
/// </summary>
public sealed class Tween
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(0.2);

    private double _from;
    private double _to;
    private TimeSpan _start;
    private bool _started;

    public Tween(double value = 0)
    {
        _from = value;
        _to = value;
    }

    /// <summary>가고 있는 값.</summary>
    public double Target => _to;

    /// <summary>지금 값에서 target으로 움직이기 시작한다. 이미 그리로 가고 있으면 그대로 둔다.</summary>
    public void MoveTo(double target, TimeSpan now)
    {
        if (target == _to)
        {
            return;
        }

        _from = At(now);
        _to = target;
        _start = now;
        _started = true;
    }

    /// <summary>움직이지 않고 바로 그 값이 된다.</summary>
    public void Set(double value)
    {
        _from = value;
        _to = value;
        _started = false;
    }

    public double At(TimeSpan now)
    {
        if (!_started)
        {
            return _to;
        }

        var progress = (now - _start) / Duration;
        if (progress >= 1)
        {
            return _to;
        }

        return progress <= 0 ? _from : _from + ((_to - _from) * progress);
    }

    public bool IsMoving(TimeSpan now) => _started && now - _start < Duration;
}

/// <summary>
/// 전체 화면 HUD를 열 때 한 번 도는 등장 효과의 진행(06 문서 6절). elapsed는 연 뒤로 흐른 시간이다.
/// 테두리와 지시선이 0.5초 동안 그려지고, 그 끝에 내용이 나타나고, 스캔 라인이 위에서 아래로 한 번 지나간다.
/// </summary>
public static class Entrance
{
    public static readonly TimeSpan Outline = TimeSpan.FromSeconds(0.5);

    public static readonly TimeSpan ContentStart = TimeSpan.FromSeconds(0.35);

    public static readonly TimeSpan ContentEnd = TimeSpan.FromSeconds(0.65);

    public static readonly TimeSpan Scan = TimeSpan.FromSeconds(0.9);

    /// <summary>테두리와 지시선이 그려진 비율(0~1).</summary>
    public static double OutlineProgress(TimeSpan elapsed) => Math.Clamp(elapsed / Outline, 0, 1);

    /// <summary>패널 안 내용의 불투명도(0~1).</summary>
    public static double ContentOpacity(TimeSpan elapsed) =>
        Math.Clamp((elapsed - ContentStart) / (ContentEnd - ContentStart), 0, 1);

    /// <summary>스캔 라인의 자리. 0이 화면의 위, 1이 아래다. 다 지나갔으면 null이다.</summary>
    public static double? ScanPosition(TimeSpan elapsed) =>
        elapsed >= Scan ? null : Math.Clamp(elapsed / Scan, 0, 1);

    /// <summary>효과가 다 끝났는지.</summary>
    public static bool IsDone(TimeSpan elapsed) => elapsed >= Scan;
}
