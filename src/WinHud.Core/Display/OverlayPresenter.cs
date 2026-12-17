using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Display;

/// <summary>
/// 저장소의 값으로 오버레이에 그릴 것을 만든다(설계 4절, 7절).
/// 값이 없거나 실패했으면 "—", 주기의 3배 넘게 갱신되지 않았으면 흐리게, 사용률이 기준을 넘으면 경고 단계다.
/// </summary>
public static class OverlayPresenter
{
    public const string NoAgenda = "일정 없음";
    public const string Disconnected = "연결 없음";
    public const string SettingsWarning = "설정 파일을 읽지 못함";
    public const string ReceivedSuffix = " 받음";

    /// <summary>네트워크 그래프 세로축의 아래 한도(초당 바이트, 100 KB/s). 쉬는 동안의 작은 흔들림이 크게 보이지 않게 한다.</summary>
    public const double NetworkScaleFloor = 100 * 1024;

    /// <summary>now는 화면의 시간대에서 본 현재 시각이다. 시계와 날짜, 다음 일정, 오래된 값의 기준이다.</summary>
    public static OverlayView Build(SnapshotStore store, OverlayOptions options, DateTimeOffset now)
    {
        var sensors = Latest(store, MetricKeys.Sensors, options, now);
        var cpu = Latest(store, MetricKeys.CpuTotal, options, now);
        var gpu = Latest(store, MetricKeys.Gpu, options, now);
        var memory = Latest(store, MetricKeys.Memory, options, now);

        return new OverlayView(
            DisplayFormat.Clock(now),
            DisplayFormat.Date(now),
            Gauge(Pick(cpu, percent => percent), Temperature(sensors, panel => panel.CpuTemperature), options.Thresholds),
            Gauge(Pick(gpu, usage => usage.UsagePercent), Temperature(sensors, panel => panel.GpuTemperature), options.Thresholds),
            Gauge(Pick(memory, usage => usage.UsedPercent), new ShownText("", false), options.Thresholds),
            Network(Latest(store, MetricKeys.Network, options, now)),
            Agenda(store, options, now),
            options.SettingsUnreadable ? SettingsWarning : null);
    }

    /// <summary>
    /// 긴 형식에 그릴 것(05 문서 14.3절, 14.4절). 짧은 형식과 같은 줄은 Build와 같게 만들고,
    /// 그래프는 history에서, 일정 칸은 들어가는 줄 수(agendaLines)만큼 만든다.
    /// </summary>
    public static TallView BuildTall(SnapshotStore store, MetricHistory history, OverlayOptions options, DateTimeOffset now, int agendaLines)
    {
        var network = NetworkGraph(history);

        return new TallView(
            Build(store, options, now),
            Percent(history.Values(HistorySeries.Cpu)),
            Percent(history.Values(HistorySeries.Gpu)),
            Percent(history.Values(HistorySeries.Memory)),
            network.Down,
            network.Up,
            network.Scale,
            AgendaLines(store, options, now, agendaLines));
    }

    /// <summary>
    /// 네트워크 그래프의 두 선과, 세로축의 맨 위가 뜻하는 속도(05 문서 14.4절). 긴 형식과 전체 화면이 함께 쓴다.
    /// </summary>
    internal static (GraphLine Down, GraphLine Up, string Scale) NetworkGraph(MetricHistory history)
    {
        var down = history.Values(HistorySeries.NetworkDown);
        var up = history.Values(HistorySeries.NetworkUp);
        var scale = down.Concat(up).Where(value => value.HasValue).Select(value => value!.Value).DefaultIfEmpty(0).Max();
        scale = Math.Max(NetworkScaleFloor, scale);
        return (Scaled(down, scale), Scaled(up, scale), DisplayFormat.Rate(scale));
    }

    internal static GraphLine Percent(IReadOnlyList<double?> values) => Scaled(values, 100);

    private static GraphLine Scaled(IReadOnlyList<double?> values, double top) =>
        new(values.Select(value => value is { } v ? Math.Clamp(v / top, 0, 1) : (double?)null).ToArray());

    // 짧은 형식의 일정 줄과 같은 규칙으로, 다음 일정 하나 대신 오늘 남은 일정을 들어가는 만큼 보인다.
    // 다 못 넣으면 마지막 줄을 "외 N개"로 쓴다. 줄이 아무리 적어도 일정 하나와 "외 N개"는 보인다.
    private static AgendaList AgendaLines(SnapshotStore store, OverlayOptions options, DateTimeOffset now, int agendaLines)
    {
        if (!options.AgendaConfigured)
        {
            return AgendaList.Hidden;
        }

        if (!store.TryGetLastOk(MetricKeys.Agenda, out var lastOk) || lastOk.Value is null)
        {
            return new AgendaList(true, new[] { DisplayFormat.Missing }, null, null, false);
        }

        // 다음 일정(CalendarClient.Next)과 같은 기준이다: 종일 일정은 빼고, 끝나지 않은 것을 시작 순으로.
        var remaining = lastOk.Value
            .Where(item => !item.IsAllDay && item.End > now)
            .OrderBy(item => item.Start)
            .Select(item => EventLine(item, now))
            .ToList();

        IReadOnlyList<string> lines;
        string? more = null;
        if (remaining.Count == 0)
        {
            lines = new[] { NoAgenda };
        }
        else if (remaining.Count <= Math.Max(1, agendaLines))
        {
            lines = remaining;
        }
        else
        {
            var shown = Math.Max(1, agendaLines - 1);
            lines = remaining.Take(shown).ToList();
            more = $"외 {remaining.Count - shown}개";
        }

        var (receivedAt, dimmed) = State(store, MetricKeys.Agenda, options, lastOk.Time, now);
        return new AgendaList(true, lines, more, receivedAt, dimmed);
    }

    internal static string EventLine(AgendaItem item, DateTimeOffset now) =>
        (DisplayFormat.Clock(item.Start.ToOffset(now.Offset)) + " " + OneLine(item.Title)).TrimEnd();

    // 마지막 조회가 실패했으면 받은 시각을 붙이고 흐리게, 아니면 오래됐을 때만 흐리게(설계 7절). 일정과 날씨가 쓴다.
    internal static (string? ReceivedAt, bool IsDimmed) State<T>(SnapshotStore store, MetricKey<T> key, OverlayOptions options, DateTimeOffset received, DateTimeOffset now)
    {
        var failed = store.TryGetLatest(key, out var latest) && !latest.IsOk;
        return failed
            ? (DisplayFormat.Clock(received.ToOffset(now.Offset)) + ReceivedSuffix, true)
            : (null, IsStale(options, key.Name, received, now));
    }

    // 가장 최근 값이 정상일 때만 값이 있다. 실패와 미지원은 값이 없는 것으로 본다.
    internal static Shown<T> Latest<T>(SnapshotStore store, MetricKey<T> key, OverlayOptions options, DateTimeOffset now)
    {
        if (!store.TryGetLatest(key, out var reading) || !reading.IsOk || reading.Value is null)
        {
            return new Shown<T>(false, default, false);
        }

        return new Shown<T>(true, reading.Value, IsStale(options, key.Name, reading.Time, now));
    }

    private static bool IsStale(OverlayOptions options, string name, DateTimeOffset readingTime, DateTimeOffset now) =>
        options.Intervals.TryGetValue(name, out var interval) && Freshness.IsStale(readingTime, interval, now);

    internal static Shown<double> Pick<T>(Shown<T> shown, Func<T, double> pick)
    {
        if (!shown.HasValue)
        {
            return new Shown<double>(false, 0, false);
        }

        var value = pick(shown.Value!);
        return double.IsNaN(value) ? new Shown<double>(false, 0, false) : new Shown<double>(true, value, shown.IsStale);
    }

    internal static GaugeRow Gauge(Shown<double> usage, ShownText temperature, ThresholdSettings thresholds)
    {
        if (!usage.HasValue)
        {
            return new GaugeRow(DisplayFormat.Missing, 0, ThresholdLevel.Normal, false, temperature.Text, temperature.IsStale);
        }

        var percent = Math.Clamp(usage.Value, 0, 100);
        return new GaugeRow(
            DisplayFormat.Percent(percent),
            percent / 100,
            Thresholds.Classify(percent, thresholds.Warn, thresholds.Critical),
            usage.IsStale,
            temperature.Text,
            temperature.IsStale);
    }

    internal static ShownText Temperature(Shown<SensorPanel> sensors, Func<SensorPanel, double?> pick)
    {
        var value = sensors.HasValue ? pick(sensors.Value!) : null;
        return value is { } celsius
            ? new ShownText(DisplayFormat.Temperature(celsius), sensors.IsStale)
            : new ShownText(DisplayFormat.Missing, false);
    }

    private static NetworkRow Network(Shown<NetworkState> network)
    {
        if (!network.HasValue)
        {
            return new NetworkRow(null, DisplayFormat.Missing, DisplayFormat.Missing, false);
        }

        var state = network.Value!;
        return state.IsConnected
            ? new NetworkRow(null, DisplayFormat.Rate(state.DownBytesPerSecond), DisplayFormat.Rate(state.UpBytesPerSecond), network.IsStale)
            : new NetworkRow(Disconnected, "", "", network.IsStale);
    }

    private static AgendaRow Agenda(SnapshotStore store, OverlayOptions options, DateTimeOffset now)
    {
        if (!options.AgendaConfigured)
        {
            return AgendaRow.Hidden;
        }

        if (!store.TryGetLastOk(MetricKeys.Agenda, out var lastOk) || lastOk.Value is null)
        {
            return new AgendaRow(true, DisplayFormat.Missing, null, false);
        }

        // 다음 일정은 받을 때가 아니라 그릴 때 고른다. 받은 뒤에도 시간이 흐르면 바뀐다.
        var next = CalendarClient.Next(lastOk.Value, now);
        var text = next is null ? NoAgenda : EventLine(next, now);

        // 설계 7절: 마지막 조회가 실패하면 마지막으로 받은 값을 유지하고 받은 시각을 함께 보인다.
        var (receivedAt, dimmed) = State(store, MetricKeys.Agenda, options, lastOk.Time, now);
        return new AgendaRow(true, text, receivedAt, dimmed);
    }

    internal static string OneLine(string text) => text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
}

/// <summary>저장소에서 꺼낸 값 하나. 가장 최근 값이 정상일 때만 HasValue다. IsStale이면 화면에서 흐리게 보인다.</summary>
internal readonly record struct Shown<T>(bool HasValue, T? Value, bool IsStale);

/// <summary>화면에 쓸 글자 하나와, 그것을 흐리게 보일지.</summary>
internal readonly record struct ShownText(string Text, bool IsStale);
