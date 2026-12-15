namespace WinHud.Core.Metrics;

/// <summary>항목별 최신 값, 마지막으로 성공한 값, 최근 이력을 보관하고, 값이 들어오면 알린다.</summary>
public sealed class SnapshotStore
{
    public const int HistoryCapacity = 120;

    private readonly object _gate = new();
    private readonly Dictionary<string, object> _series = new();

    /// <summary>값이 새로 들어올 때마다 항목 이름과 함께 불린다. 값을 넣은 스레드에서 불린다.</summary>
    public event Action<string>? Changed;

    public void Publish<T>(MetricKey<T> key, MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is null)
            {
                series = new Series<T>();
                _series[key.Name] = series;
            }

            if (series.Items.Count == HistoryCapacity)
            {
                series.Items.RemoveAt(0);
            }

            series.Items.Add(reading);
            if (reading.IsOk)
            {
                series.LastOk = reading;
            }
        }

        Changed?.Invoke(key.Name);
    }

    public bool TryGetLatest<T>(MetricKey<T> key, out MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is not null && series.Items.Count > 0)
            {
                reading = series.Items[^1];
                return true;
            }
        }

        reading = default;
        return false;
    }

    /// <summary>마지막으로 성공한 값. 그 뒤에 실패가 이어져 이력에서 밀려나도 남아 있다.</summary>
    public bool TryGetLastOk<T>(MetricKey<T> key, out MetricReading<T> reading)
    {
        lock (_gate)
        {
            var series = Find(key);
            if (series is not null && series.LastOk.HasValue)
            {
                reading = series.LastOk.Value;
                return true;
            }
        }

        reading = default;
        return false;
    }

    public IReadOnlyList<MetricReading<T>> History<T>(MetricKey<T> key)
    {
        lock (_gate)
        {
            var series = Find(key);
            return series is null ? Array.Empty<MetricReading<T>>() : series.Items.ToArray();
        }
    }

    private Series<T>? Find<T>(MetricKey<T> key)
    {
        if (!_series.TryGetValue(key.Name, out var existing))
        {
            return null;
        }

        return existing as Series<T>
            ?? throw new InvalidOperationException($"Metric '{key.Name}' already holds a different value type.");
    }

    private sealed class Series<T>
    {
        public List<MetricReading<T>> Items { get; } = new();

        public MetricReading<T>? LastOk { get; set; }
    }
}
