namespace WinHud.Core.Metrics;

/// <summary>값 하나를 읽어 저장소에 넣는 수집기의 기반 클래스.</summary>
public abstract class MetricSource<T> : IMetricSource
{
    private readonly SnapshotStore _store;
    private readonly TimeProvider _time;

    protected MetricSource(MetricKey<T> key, TimeSpan interval, SnapshotStore store, TimeProvider time)
    {
        Key = key;
        Interval = interval;
        _store = store;
        _time = time;
    }

    public MetricKey<T> Key { get; }

    public string Name => Key.Name;

    public TimeSpan Interval { get; }

    public async Task PollAsync(CancellationToken cancellationToken)
    {
        var value = await ReadAsync(cancellationToken).ConfigureAwait(false);
        _store.Publish(Key, MetricReading<T>.Ok(value, _time.GetUtcNow()));
    }

    public void PublishFailed() => _store.Publish(Key, MetricReading<T>.Failed(_time.GetUtcNow()));

    public void PublishUnsupported() => _store.Publish(Key, MetricReading<T>.Unsupported(_time.GetUtcNow()));

    protected abstract Task<T> ReadAsync(CancellationToken cancellationToken);
}
