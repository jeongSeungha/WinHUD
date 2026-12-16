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
            Gauge(Pick(memory, usage => usage.UsedPercent), new Reading("", false), options.Thresholds),
            Network(Latest(store, MetricKeys.Network, options, now)),
            Agenda(store, options, now),
            options.SettingsUnreadable ? SettingsWarning : null);
    }

    // 가장 최근 값이 정상일 때만 값이 있다. 실패와 미지원은 값이 없는 것으로 본다.
    private static Shown<T> Latest<T>(SnapshotStore store, MetricKey<T> key, OverlayOptions options, DateTimeOffset now)
    {
        if (!store.TryGetLatest(key, out var reading) || !reading.IsOk || reading.Value is null)
        {
            return new Shown<T>(false, default, false);
        }

        return new Shown<T>(true, reading.Value, IsStale(options, key.Name, reading.Time, now));
    }

    private static bool IsStale(OverlayOptions options, string name, DateTimeOffset readingTime, DateTimeOffset now) =>
        options.Intervals.TryGetValue(name, out var interval) && Freshness.IsStale(readingTime, interval, now);

    private static Shown<double> Pick<T>(Shown<T> shown, Func<T, double> pick)
    {
        if (!shown.HasValue)
        {
            return new Shown<double>(false, 0, false);
        }

        var value = pick(shown.Value!);
        return double.IsNaN(value) ? new Shown<double>(false, 0, false) : new Shown<double>(true, value, shown.IsStale);
    }

    private static GaugeRow Gauge(Shown<double> usage, Reading temperature, ThresholdSettings thresholds)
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

    private static Reading Temperature(Shown<SensorPanel> sensors, Func<SensorPanel, double?> pick)
    {
        var value = sensors.HasValue ? pick(sensors.Value!) : null;
        return value is { } celsius
            ? new Reading(DisplayFormat.Temperature(celsius), sensors.IsStale)
            : new Reading(DisplayFormat.Missing, false);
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
        var text = next is null ? NoAgenda : (DisplayFormat.Clock(next.Start.ToOffset(now.Offset)) + " " + OneLine(next.Title)).TrimEnd();

        var failed = store.TryGetLatest(MetricKeys.Agenda, out var latest) && !latest.IsOk;
        if (failed)
        {
            // 설계 7절: 마지막으로 받은 값을 유지하고 받은 시각을 함께 보인다.
            return new AgendaRow(true, text, DisplayFormat.Clock(lastOk.Time.ToOffset(now.Offset)) + ReceivedSuffix, true);
        }

        return new AgendaRow(true, text, null, IsStale(options, MetricKeys.Agenda.Name, lastOk.Time, now));
    }

    private static string OneLine(string text) => text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');

    private readonly record struct Shown<T>(bool HasValue, T? Value, bool IsStale);

    private readonly record struct Reading(string Text, bool IsStale);
}
