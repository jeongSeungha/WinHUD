namespace WinHud.Sources.Windows;

/// <summary>SamplePair가 쓰는 시간 기준.</summary>
internal static class SamplePair
{
    /// <summary>직전에 읽은 값이 이보다 오래됐으면 버리고 새로 두 번 읽는다.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(5);

    /// <summary>새로 두 번 읽을 때 그 사이에 두는 간격.</summary>
    public static readonly TimeSpan PrimeDelay = TimeSpan.FromMilliseconds(250);
}

/// <summary>
/// 두 번 읽은 차이로 계산하는 항목(CPU 사용률 등)을 위해 직전에 읽은 값을 들고 있는다.
/// 처음 읽을 때와 오래 쉬었다가 읽을 때는 짧은 간격으로 두 번 읽는다.
/// 그러지 않으면 전체 화면을 다시 열었을 때 닫혀 있던 동안의 평균이 첫 값으로 나온다.
/// </summary>
internal sealed class SamplePair<T>
{
    private readonly Func<T> _read;
    private readonly TimeProvider _time;
    private T _previous = default!;
    private long _previousStamp;
    private bool _hasPrevious;

    public SamplePair(Func<T> read, TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    public async Task<(T Previous, T Current)> NextAsync(CancellationToken cancellationToken)
    {
        if (!_hasPrevious || _time.GetElapsedTime(_previousStamp) > SamplePair.MaxGap)
        {
            _hasPrevious = false;
            _previous = _read();
            await Task.Delay(SamplePair.PrimeDelay, _time, cancellationToken).ConfigureAwait(false);
        }

        var previous = _previous;
        var current = _read();
        _previous = current;
        _previousStamp = _time.GetTimestamp();
        _hasPrevious = true;
        return (previous, current);
    }
}
