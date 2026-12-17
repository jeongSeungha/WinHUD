using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Display;

/// <summary>
/// 저장소의 값으로 전체 화면 HUD에 그릴 것을 만든다(06 문서 5절).
/// 값이 없을 때, 실패했을 때, 오래됐을 때의 규칙은 오버레이(OverlayPresenter)와 같다.
/// </summary>
public static class FullscreenPresenter
{
    public const string Title = "WINHUD SYSTEM";
    public const string Subtitle = "SYSTEM MONITOR";
    public const string Online = "ONLINE";
    public const string Offline = "OFFLINE";
    public const string Playing = "PLAYING";
    public const string Paused = "PAUSED";
    public const string NoMedia = "재생 중인 미디어 없음";
    public const string NoCalendar = "일정 주소 없음";
    public const string NoLocation = "좌표 없음";
    public const string AllDay = "종일";
    public const string OpenClose = "열기 · 닫기";
    public const string Close = "닫기";
    public const string Unavailable = "사용할 수 없음";
    public const string Escape = "Esc";

    /// <summary>드라이브 줄의 수. 넘으면 "외 N개"를 적는다.</summary>
    public const int DiskRows = 4;

    /// <summary>온도와 팬 목록의 줄 수. 넘으면 마지막 줄을 "외 N개"로 쓴다.</summary>
    public const int ThermalRows = 8;

    /// <summary>타임라인 아래에 적는 남은 일정의 수.</summary>
    public const int AgendaRows = 3;

    public const int ProcessRows = 5;
    public const int ForecastHours = 6;

    /// <summary>논리 프로세서 막대의 수. 그보다 많으면 앞의 것만 그린다.</summary>
    public const int MaxCores = 64;

    /// <summary>온도 막대의 눈금 끝(°C).</summary>
    public const double TemperatureScale = 100;

    /// <summary>다른 프로그램이 준 글자(창 제목, 곡 이름 등)를 화면에 넘길 때의 길이 한도. 창은 그 안에서 끝을 줄여 그린다.</summary>
    public const int MaxTextLength = 200;

    /// <summary>now는 화면의 시간대에서 본 현재 시각이다. history는 오버레이의 그래프와 같은 최근 2분 기록이다.</summary>
    public static FullscreenView Build(SnapshotStore store, MetricHistory history, FullscreenOptions options, DateTimeOffset now)
    {
        var basics = options.Basics;
        var thresholds = basics.Thresholds;

        var sensors = OverlayPresenter.Latest(store, MetricKeys.Sensors, basics, now);
        var cpu = OverlayPresenter.Pick(OverlayPresenter.Latest(store, MetricKeys.CpuTotal, basics, now), percent => percent);
        var gpuReading = OverlayPresenter.Latest(store, MetricKeys.Gpu, basics, now);
        var gpu = OverlayPresenter.Pick(gpuReading, usage => usage.UsagePercent);
        var memoryReading = OverlayPresenter.Latest(store, MetricKeys.Memory, basics, now);
        var memory = OverlayPresenter.Pick(memoryReading, usage => usage.UsedPercent);
        var network = OverlayPresenter.Latest(store, MetricKeys.Network, basics, now);
        var ping = OverlayPresenter.Pick(OverlayPresenter.Latest(store, MetricKeys.Ping, basics, now), milliseconds => milliseconds);

        var cpuGauge = OverlayPresenter.Gauge(cpu, OverlayPresenter.Temperature(sensors, panel => panel.CpuTemperature), thresholds);
        var gpuGauge = OverlayPresenter.Gauge(gpu, OverlayPresenter.Temperature(sensors, panel => panel.GpuTemperature), thresholds);
        var memoryGauge = OverlayPresenter.Gauge(memory, new ShownText("", false), thresholds);
        var link = Link(network);
        var load = LoadStatus.Worst(thresholds, Usage(cpu), Usage(gpu), Usage(memory));

        return new FullscreenView(
            new TitleView(Title, Subtitle, link.Text, link.IsStale, basics.SettingsUnreadable ? OverlayPresenter.SettingsWarning : null),
            new CoreView(
                cpuGauge,
                gpuGauge,
                memoryGauge,
                LoadStatus.Word(load),
                load ?? ThresholdLevel.Normal,
                new Callout("CPU", cpuGauge.Percent, cpuGauge.Temperature, cpuGauge.IsStale, cpuGauge.TemperatureIsStale),
                new Callout("GPU", gpuGauge.Percent, gpuGauge.Temperature, gpuGauge.IsStale, gpuGauge.TemperatureIsStale),
                MemoryCallout(memoryGauge, memoryReading),
                LinkCallout(link, network, ping)),
            new ClockPanel(DisplayFormat.ClockSeconds(now), DisplayFormat.Date(now), Bar("CPU", cpuGauge), Bar("MEM", memoryGauge)),
            Diagnostics(store, history, basics, now, gpuGauge, gpuReading, sensors),
            Network(history, link, network, ping),
            Thermal(sensors),
            Media(store, basics, now),
            Schedule(store, basics, now),
            Weather(store, options, now),
            Window(store, basics, now),
            Processes(store, basics, now),
            new ControlsPanel(
                new ControlRow(options.Hotkey, options.HotkeyRegistered ? OpenClose : Unavailable, !options.HotkeyRegistered),
                new ControlRow(Escape, Close, false)));
    }

    private static double? Usage(Shown<double> usage) => usage.HasValue ? usage.Value : (double?)null;

    private static BarRow Bar(string label, GaugeRow gauge) =>
        new(label, gauge.Percent, gauge.Fraction, gauge.Level, gauge.IsStale);

    private static ShownText Link(Shown<NetworkState> network) =>
        network.HasValue
            ? new ShownText(network.Value!.IsConnected ? Online : Offline, network.IsStale)
            : new ShownText(DisplayFormat.Missing, false);

    private static bool IsOnline(Shown<NetworkState> network) => network.HasValue && network.Value!.IsConnected;

    private static string PingText(Shown<double> ping) =>
        ping.HasValue ? DisplayFormat.Milliseconds(ping.Value) : DisplayFormat.Missing;

    private static Callout MemoryCallout(GaugeRow gauge, Shown<MemoryUsage> memory)
    {
        var sizes = memory.HasValue && memory.Value!.TotalBytes > 0
            ? DisplayFormat.Sizes(memory.Value.UsedBytes, memory.Value.TotalBytes)
            : DisplayFormat.Missing;
        return new Callout("MEMORY", gauge.Percent, sizes, gauge.IsStale, memory.IsStale);
    }

    // 연결이 없으면 핑을 읽은 값이 남아 있어도 "—"로 적는다.
    private static Callout LinkCallout(ShownText link, Shown<NetworkState> network, Shown<double> ping)
    {
        var online = IsOnline(network);
        return new Callout("LINK", link.Text, online ? PingText(ping) : DisplayFormat.Missing, link.IsStale, online && ping.IsStale);
    }

    private static DiagnosticsPanel Diagnostics(
        SnapshotStore store,
        MetricHistory history,
        OverlayOptions basics,
        DateTimeOffset now,
        GaugeRow gpuGauge,
        Shown<GpuUsage> gpu,
        Shown<SensorPanel> sensors)
    {
        var cores = OverlayPresenter.Latest(store, MetricKeys.CpuCores, basics, now);
        var coreBars = cores.HasValue
            ? cores.Value!.Take(MaxCores).Select(percent => double.IsNaN(percent) ? 0 : Math.Clamp(percent / 100, 0, 1))
            : Enumerable.Empty<double>();

        var disks = OverlayPresenter.Latest(store, MetricKeys.Disks, basics, now);
        ViewList<BarRow> diskRows;
        string? moreDisks = null;
        if (disks.HasValue)
        {
            var all = disks.Value!;
            diskRows = new ViewList<BarRow>(all.Take(DiskRows).Select(disk => new BarRow(
                Shorten(disk.Name),
                DisplayFormat.Sizes(disk.UsedBytes, disk.TotalBytes),
                Math.Clamp(disk.UsedPercent / 100, 0, 1),
                ThresholdLevel.Normal,
                disks.IsStale)));
            if (all.Count > DiskRows)
            {
                moreDisks = More(all.Count - DiskRows);
            }
        }
        else
        {
            diskRows = ViewList.Of(BarRow.Missing("DISK"));
        }

        return new DiagnosticsPanel(
            OverlayPresenter.Percent(history.Values(HistorySeries.Cpu)),
            new ViewList<double>(coreBars),
            cores.IsStale,
            Bar("GPU", gpuGauge),
            Vram(gpu),
            TemperatureBar("CPU TEMP", sensors, panel => panel.CpuTemperature),
            TemperatureBar("GPU TEMP", sensors, panel => panel.GpuTemperature),
            diskRows,
            moreDisks);
    }

    private static BarRow Vram(Shown<GpuUsage> gpu)
    {
        if (!gpu.HasValue || gpu.Value!.VramTotalBytes == 0)
        {
            return BarRow.Missing("VRAM");
        }

        var usage = gpu.Value!;
        return new BarRow(
            "VRAM",
            DisplayFormat.Sizes(usage.VramUsedBytes, usage.VramTotalBytes),
            Math.Clamp(usage.VramPercent / 100, 0, 1),
            ThresholdLevel.Normal,
            gpu.IsStale);
    }

    // 온도에는 색 기준이 없다. 막대는 0~100°C의 어디쯤인지만 보인다.
    private static BarRow TemperatureBar(string label, Shown<SensorPanel> sensors, Func<SensorPanel, double?> pick)
    {
        var value = sensors.HasValue ? pick(sensors.Value!) : null;
        return value is { } celsius && !double.IsNaN(celsius)
            ? new BarRow(label, DisplayFormat.Temperature(celsius), Math.Clamp(celsius / TemperatureScale, 0, 1), ThresholdLevel.Normal, sensors.IsStale)
            : BarRow.Missing(label);
    }

    private static NetworkPanel Network(MetricHistory history, ShownText link, Shown<NetworkState> network, Shown<double> ping)
    {
        var graph = OverlayPresenter.NetworkGraph(history);
        var online = IsOnline(network);
        var state = network.Value;
        return new NetworkPanel(
            link.Text,
            graph.Down,
            graph.Up,
            graph.Scale,
            online ? DisplayFormat.Rate(state!.DownBytesPerSecond) : DisplayFormat.Missing,
            online ? DisplayFormat.Rate(state!.UpBytesPerSecond) : DisplayFormat.Missing,
            online && Shorten(state!.Address).Length > 0 ? Shorten(state.Address) : DisplayFormat.Missing,
            online ? PingText(ping) : DisplayFormat.Missing,
            link.IsStale,
            online && ping.IsStale);
    }

    private static ThermalPanel Thermal(Shown<SensorPanel> sensors)
    {
        var rows = sensors.HasValue
            ? sensors.Value!.Temperatures.Concat(sensors.Value.Fans).Select(SensorLine).ToList()
            : new List<LabelValue>();
        if (rows.Count == 0)
        {
            return new ThermalPanel(ViewList.Of(new LabelValue(DisplayFormat.Missing, "")), null, false);
        }

        if (rows.Count <= ThermalRows)
        {
            return new ThermalPanel(new ViewList<LabelValue>(rows), null, sensors.IsStale);
        }

        var shown = ThermalRows - 1;
        return new ThermalPanel(new ViewList<LabelValue>(rows.Take(shown)), More(rows.Count - shown), sensors.IsStale);
    }

    private static LabelValue SensorLine(SensorRow row) => new(
        Shorten(row.Label),
        row.Kind == SensorKind.Fan ? DisplayFormat.Rpm(row.Value) : DisplayFormat.Temperature(row.Value));

    private static MediaPanel Media(SnapshotStore store, OverlayOptions basics, DateTimeOffset now)
    {
        var media = OverlayPresenter.Latest(store, MetricKeys.Media, basics, now);
        if (!media.HasValue)
        {
            return new MediaPanel("", null, DisplayFormat.Missing, "", null, false, 0, "", "", false);
        }

        var info = media.Value!;
        var title = Shorten(info.Title);
        var artist = Shorten(info.Artist);
        if (title.Length == 0 && artist.Length == 0)
        {
            return new MediaPanel("", NoMedia, "", "", null, false, 0, "", "", false);
        }

        // 지금 위치는 받은 값이 아니라 그릴 때 계산한다(06 문서 4절).
        var at = MediaProgress.At(info, now);
        return new MediaPanel(
            info.IsPlaying ? Playing : Paused,
            null,
            title,
            artist,
            info.Artwork,
            at.HasValue,
            at?.Fraction ?? 0,
            at is { } position ? MediaProgress.Format(position.Position) : "",
            at is { } length ? MediaProgress.Format(length.Duration) : "",
            media.IsStale);
    }

    private static SchedulePanel Schedule(SnapshotStore store, OverlayOptions basics, DateTimeOffset now)
    {
        if (!basics.AgendaConfigured)
        {
            var empty = AgendaTimeline.Build(Array.Empty<AgendaItem>(), now);
            return new SchedulePanel(NoCalendar, empty.Blocks, empty.Now, null, ViewList<string>.Empty, null, false);
        }

        if (!store.TryGetLastOk(MetricKeys.Agenda, out var lastOk) || lastOk.Value is null)
        {
            var empty = AgendaTimeline.Build(Array.Empty<AgendaItem>(), now);
            return new SchedulePanel(null, empty.Blocks, empty.Now, null, ViewList.Of(DisplayFormat.Missing), null, false);
        }

        // 남은 일정은 오버레이와 같은 기준으로 고른다: 종일 일정은 빼고, 끝나지 않은 것을 시작 순으로.
        var timeline = AgendaTimeline.Build(lastOk.Value, now);
        var lines = lastOk.Value
            .Where(item => !item.IsAllDay && item.End > now)
            .OrderBy(item => item.Start)
            .Take(AgendaRows)
            .Select(item => Shorten(OverlayPresenter.EventLine(item, now)))
            .ToList();
        if (lines.Count == 0)
        {
            lines.Add(OverlayPresenter.NoAgenda);
        }

        var (receivedAt, dimmed) = OverlayPresenter.State(store, MetricKeys.Agenda, basics, lastOk.Time, now);
        return new SchedulePanel(null, timeline.Blocks, timeline.Now, AllDayLine(timeline.AllDay), new ViewList<string>(lines), receivedAt, dimmed);
    }

    // "종일 연차" 또는 "종일 연차 외 1개".
    private static string? AllDayLine(ViewList<string> titles)
    {
        if (titles.Count == 0)
        {
            return null;
        }

        var line = (AllDay + " " + Shorten(titles[0])).TrimEnd();
        return titles.Count == 1 ? line : line + " " + More(titles.Count - 1);
    }

    private static WeatherPanel Weather(SnapshotStore store, FullscreenOptions options, DateTimeOffset now)
    {
        if (!options.WeatherConfigured)
        {
            return new WeatherPanel(NoLocation, "", "", ViewList<ForecastCell>.Empty, null, null, false);
        }

        if (!store.TryGetLastOk(MetricKeys.Weather, out var lastOk) || lastOk.Value is null)
        {
            return new WeatherPanel(null, DisplayFormat.Missing, "", ViewList<ForecastCell>.Empty, WeatherClient.Attribution, null, false);
        }

        var report = lastOk.Value;
        var hours = report.Hourly
            .Take(ForecastHours)
            .Select(hour => new ForecastCell(DisplayFormat.Hour(hour.Time.ToOffset(now.Offset)), DisplayFormat.Temperature(hour.TemperatureC)));
        var (receivedAt, dimmed) = OverlayPresenter.State(store, MetricKeys.Weather, options.Basics, lastOk.Time, now);
        return new WeatherPanel(
            null,
            DisplayFormat.Temperature(report.TemperatureC),
            WeatherCodes.Describe(report.WeatherCode),
            new ViewList<ForecastCell>(hours),
            WeatherClient.Attribution,
            receivedAt,
            dimmed);
    }

    private static WindowPanel Window(SnapshotStore store, OverlayOptions basics, DateTimeOffset now)
    {
        var window = OverlayPresenter.Latest(store, MetricKeys.ActiveWindow, basics, now);
        if (!window.HasValue)
        {
            return new WindowPanel(DisplayFormat.Missing, "", false);
        }

        var title = Shorten(window.Value!.Title);
        var process = Shorten(window.Value.ProcessName);
        if (title.Length == 0 && process.Length == 0)
        {
            return new WindowPanel(DisplayFormat.Missing, "", false);
        }

        return new WindowPanel(title.Length == 0 ? DisplayFormat.Missing : title, process, window.IsStale);
    }

    private static ProcessesPanel Processes(SnapshotStore store, OverlayOptions basics, DateTimeOffset now)
    {
        var processes = OverlayPresenter.Latest(store, MetricKeys.Processes, basics, now);
        if (!processes.HasValue)
        {
            return new ProcessesPanel(ViewList.Of(new ProcessRow(DisplayFormat.Missing, "", 0)), false);
        }

        var top = processes.Value!
            .Select(process => (Name: Shorten(process.Name), Cpu: double.IsNaN(process.CpuPercent) ? 0 : Math.Max(0, process.CpuPercent)))
            .OrderByDescending(process => process.Cpu)
            .Take(ProcessRows)
            .ToList();
        var largest = top.Count == 0 ? 0 : top[0].Cpu;
        var rows = top.Select(process => new ProcessRow(
            process.Name,
            DisplayFormat.PercentFine(process.Cpu),
            largest > 0 ? Math.Clamp(process.Cpu / largest, 0, 1) : 0));
        return new ProcessesPanel(new ViewList<ProcessRow>(rows), processes.IsStale);
    }

    private static string More(int count) => $"외 {count}개";

    // 한 줄로 만들고 길이를 제한한다.
    private static string Shorten(string text)
    {
        var line = OverlayPresenter.OneLine(text).Trim();
        return line.Length <= MaxTextLength ? line : line[..MaxTextLength];
    }
}
