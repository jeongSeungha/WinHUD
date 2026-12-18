namespace WinHud.Sources.Windows;

/// <summary>
/// 누적 바이트 수를 초당 속도로 바꾼다.
/// 처음 읽을 때, 인터페이스가 바뀌었을 때, 누적값이 줄었을 때, 오래 쉬었을 때는 비교할 값이 없으므로 0을 준다.
/// </summary>
internal sealed class ByteRate
{
    private readonly TimeProvider _time;
    private string? _interfaceId;
    private long _received;
    private long _sent;
    private long _stamp;

    public ByteRate(TimeProvider time) => _time = time;

    public (double Down, double Up) Next(string interfaceId, long received, long sent)
    {
        var now = _time.GetTimestamp();
        var elapsed = _time.GetElapsedTime(_stamp, now);
        var comparable = _interfaceId == interfaceId
            && elapsed > TimeSpan.Zero
            && elapsed <= SamplePair.MaxGap
            && received >= _received
            && sent >= _sent;
        var result = comparable
            ? ((received - _received) / elapsed.TotalSeconds, (sent - _sent) / elapsed.TotalSeconds)
            : (0.0, 0.0);

        _interfaceId = interfaceId;
        _received = received;
        _sent = sent;
        _stamp = now;
        return result;
    }
}
