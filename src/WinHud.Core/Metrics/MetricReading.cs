namespace WinHud.Core.Metrics;

public enum ReadingStatus
{
    Ok,
    Failed,
    Unsupported,
}

/// <summary>값 하나. 수치, 읽은 시각, 상태를 함께 가진다.</summary>
public readonly record struct MetricReading<T>(T? Value, DateTimeOffset Time, ReadingStatus Status)
{
    public bool IsOk => Status == ReadingStatus.Ok;

    public static MetricReading<T> Ok(T value, DateTimeOffset time) => new(value, time, ReadingStatus.Ok);

    public static MetricReading<T> Failed(DateTimeOffset time) => new(default, time, ReadingStatus.Failed);

    public static MetricReading<T> Unsupported(DateTimeOffset time) => new(default, time, ReadingStatus.Unsupported);
}
