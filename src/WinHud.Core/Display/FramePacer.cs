namespace WinHud.Core.Display;

/// <summary>
/// 전체 화면 HUD가 1초에 그리는 횟수를 상한에 맞춘다(06 문서 6절). WPF가 프레임을 그릴 차례를 알려 올 때마다 묻고,
/// 다음에 그릴 시각이 아직 안 됐으면 그 차례를 건너뛴다. 다음에 그릴 시각은 실제로 그린 시각이 아니라
/// 일정한 간격으로 잡는다. 그래야 차례가 조금씩 늦게 와도 평균이 상한에 맞는다.
/// </summary>
public sealed class FramePacer
{
    // 그릴 시각보다 이만큼(간격의 1/4) 일찍 온 차례는 받아 준다.
    // 화면의 주사율과 상한이 같을 때 차례가 조금 일찍 왔다고 절반을 건너뛰지 않게 한다.
    private const int ToleranceDivisor = 4;

    private readonly TimeSpan _tolerance;
    private TimeSpan? _due;

    public FramePacer(int maxFps)
    {
        MaxFps = Math.Max(1, maxFps);
        Interval = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / MaxFps);
        _tolerance = TimeSpan.FromTicks(Interval.Ticks / ToleranceDivisor);
    }

    public int MaxFps { get; }

    /// <summary>프레임 사이의 간격.</summary>
    public TimeSpan Interval { get; }

    /// <summary>time은 WPF가 알려 준 프레임의 시각이다(뒤로 가지 않는 시계). 이번 차례에 그리면 true다.</summary>
    public bool ShouldRender(TimeSpan time)
    {
        if (_due is not { } due)
        {
            _due = time + Interval;
            return true;
        }

        if (time < due - _tolerance)
        {
            return false;
        }

        // 한 간격 넘게 밀렸으면 밀린 만큼 몰아서 그리지 않고 지금부터 다시 센다.
        var next = due + Interval;
        _due = time >= next - _tolerance ? time + Interval : next;
        return true;
    }

    /// <summary>창을 다시 열 때 부른다. 다음 차례는 바로 그린다.</summary>
    public void Reset() => _due = null;
}
