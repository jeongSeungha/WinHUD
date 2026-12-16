using WinHud.Core.Metrics;

namespace WinHud.Core.Display;

/// <summary>긴 형식의 그래프로 그리는 값(05 문서 14.4절).</summary>
public enum HistorySeries
{
    Cpu,
    Gpu,
    Memory,
    NetworkDown,
    NetworkUp,
}

/// <summary>
/// 그래프에 쓸 최근 120초의 값. 1초에 한 칸이다(05 문서 14.4절).
/// 앱이 쥐고 있어서 수집 한 벌을 다시 만들어도 이어진다. 값이 없거나 실패면 빈 칸(null)이다.
/// </summary>
public sealed class MetricHistory
{
    public const int Capacity = 120;

    private static readonly int SeriesCount = Enum.GetValues<HistorySeries>().Length;

    // 시리즈마다 고리 모양으로 쓰는 칸. _next가 다음에 쓸 칸이고 곧 가장 오래된 칸이다.
    private readonly double?[][] _slots;
    private int _next;
    private DateTimeOffset? _last;

    public MetricHistory()
    {
        _slots = new double?[SeriesCount][];
        for (var series = 0; series < SeriesCount; series++)
        {
            _slots[series] = new double?[Capacity];
        }
    }

    /// <summary>저장소의 지금 값을 한 칸 넣는다. 지난번 뒤로 흐른 초만큼 빈 칸을 먼저 채운다.</summary>
    public void Record(SnapshotStore store, DateTimeOffset now)
    {
        if (!Advance(now))
        {
            return;
        }

        Write(HistorySeries.Cpu, Value(store, MetricKeys.CpuTotal, percent => percent));
        Write(HistorySeries.Gpu, Value(store, MetricKeys.Gpu, usage => usage.UsagePercent));
        Write(HistorySeries.Memory, Value(store, MetricKeys.Memory, usage => usage.UsedPercent));
        Write(HistorySeries.NetworkDown, Value(store, MetricKeys.Network, state => state.IsConnected ? state.DownBytesPerSecond : double.NaN));
        Write(HistorySeries.NetworkUp, Value(store, MetricKeys.Network, state => state.IsConnected ? state.UpBytesPerSecond : double.NaN));
        _next = (_next + 1) % Capacity;
    }

    /// <summary>
    /// 빈 칸을 한 칸 넣는다. 오버레이가 숨어 읽기를 멈춘 동안 쓴다.
    /// 그때 저장소에는 마지막 값이 그대로 남아 있어서 Record를 부르면 멈춘 값이 이어져 보인다.
    /// </summary>
    public void RecordGap(DateTimeOffset now)
    {
        if (!Advance(now))
        {
            return;
        }

        Gap();
    }

    /// <summary>한 시리즈의 120칸. 가장 오래된 것이 앞이고 가장 최근 것이 끝이다.</summary>
    public IReadOnlyList<double?> Values(HistorySeries series)
    {
        var slots = _slots[(int)series];
        var values = new double?[Capacity];
        for (var i = 0; i < Capacity; i++)
        {
            values[i] = slots[(_next + i) % Capacity];
        }

        return values;
    }

    // 넣을 차례인지 보고, 그 사이에 빈 초가 있으면 빈 칸으로 채운다.
    // 같은 초 안에 다시 불렸으면(0.5초 미만) 넣지 않는다. 시계가 뒤로 갔으면 거기서부터 다시 센다.
    private bool Advance(DateTimeOffset now)
    {
        var elapsed = _last is { } last ? (now - last).TotalSeconds : 1;
        if (elapsed is >= 0 and < 0.5)
        {
            return false;
        }

        var steps = elapsed < 0 ? 1 : (long)Math.Round(elapsed, MidpointRounding.AwayFromZero);
        var gaps = Math.Min(steps - 1, Capacity);
        for (var i = 0; i < gaps; i++)
        {
            Gap();
        }

        _last = now;
        return true;
    }

    private void Gap()
    {
        for (var series = 0; series < SeriesCount; series++)
        {
            _slots[series][_next] = null;
        }

        _next = (_next + 1) % Capacity;
    }

    private void Write(HistorySeries series, double? value) => _slots[(int)series][_next] = value;

    private static double? Value<T>(SnapshotStore store, MetricKey<T> key, Func<T, double> pick)
    {
        if (!store.TryGetLatest(key, out var reading) || !reading.IsOk || reading.Value is null)
        {
            return null;
        }

        var value = pick(reading.Value);
        return double.IsNaN(value) || double.IsInfinity(value) ? null : value;
    }
}
