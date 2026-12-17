using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Display;

public class FullscreenPresenterTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);

    // 2026-12-15는 화요일이다.
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 34, 56, Kst);

    private static readonly IReadOnlyDictionary<string, TimeSpan> Intervals = new Dictionary<string, TimeSpan>
    {
        [MetricKeys.CpuTotal.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.CpuCores.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Memory.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Gpu.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Disks.Name] = TimeSpan.FromSeconds(30),
        [MetricKeys.Network.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Ping.Name] = TimeSpan.FromSeconds(5),
        [MetricKeys.Processes.Name] = TimeSpan.FromSeconds(2),
        [MetricKeys.ActiveWindow.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Media.Name] = TimeSpan.FromSeconds(2),
        [MetricKeys.Sensors.Name] = TimeSpan.FromSeconds(2),
        [MetricKeys.Agenda.Name] = TimeSpan.FromMinutes(10),
        [MetricKeys.Weather.Name] = TimeSpan.FromMinutes(15),
    };

    private readonly SnapshotStore _store = new();
    private readonly MetricHistory _history = new();

    private FullscreenView Build(
        bool agendaConfigured = false,
        bool weatherConfigured = false,
        bool settingsUnreadable = false,
        string hotkey = "Ctrl+Alt+H",
        bool hotkeyRegistered = true,
        DateTimeOffset? now = null) =>
        FullscreenPresenter.Build(
            _store,
            _history,
            new FullscreenOptions(
                new OverlayOptions(new ThresholdSettings(80, 95), Intervals, agendaConfigured, settingsUnreadable),
                weatherConfigured,
                hotkey,
                hotkeyRegistered),
            now ?? Now);

    private void Publish<T>(MetricKey<T> key, T value, DateTimeOffset? time = null) =>
        _store.Publish(key, MetricReading<T>.Ok(value, time ?? Now));

    private void Fail<T>(MetricKey<T> key, DateTimeOffset? time = null) =>
        _store.Publish(key, MetricReading<T>.Failed(time ?? Now));

    private void PublishNetwork(bool connected = true, DateTimeOffset? time = null) =>
        Publish(
            MetricKeys.Network,
            connected ? new NetworkState(true, "Ethernet", "192.0.2.10", 2202009.6, 1536) : NetworkState.Disconnected,
            time);

    private void PublishSensors(double? cpu, double? gpu, SensorRow[]? temperatures = null, SensorRow[]? fans = null, DateTimeOffset? time = null) =>
        Publish(
            MetricKeys.Sensors,
            new SensorPanel(cpu, gpu, temperatures ?? Array.Empty<SensorRow>(), fans ?? Array.Empty<SensorRow>()),
            time);

    private void PublishAgenda(DateTimeOffset received, params AgendaItem[] items) =>
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Ok(items, received));

    private void PublishWeather(DateTimeOffset received, int hours = 6) =>
        Publish(
            MetricKeys.Weather,
            new WeatherReport(
                received,
                5.4,
                3,
                Enumerable.Range(0, hours).Select(hour => new HourlyForecast(At(12 + hour), 4.6 + hour, 2)).ToArray()),
            received);

    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 12, 15, hour, minute, 0, Kst);

    private static AgendaItem Event(string title, int startHour, int endHour) => new(title, At(startHour), At(endHour), false);

    private static SensorRow Temp(int number, double value) =>
        new($"/t/{number}", SensorKind.Temperature, $"온도 {number}", value);

    private static SensorRow Fan(int number, double value) => new($"/f/{number}", SensorKind.Fan, $"팬 {number}", value);

    private static MediaInfo Track(bool playing = true, MediaTimeline? timeline = null, byte[]? artwork = null) =>
        new("곡 이름", "가수", playing, timeline, artwork);

    [Fact]
    public void The_title_names_the_hud_and_the_link_state()
    {
        PublishNetwork();

        var title = Build().Title;

        Assert.Equal(new TitleView("WINHUD SYSTEM", "SYSTEM MONITOR", "ONLINE", false, null), title);
    }

    [Fact]
    public void An_unreadable_settings_file_adds_a_warning_under_the_title()
    {
        Assert.Equal("설정 파일을 읽지 못함", Build(settingsUnreadable: true).Title.Warning);
    }

    [Fact]
    public void An_empty_store_shows_dashes_and_empty_bars()
    {
        var view = Build();

        var gauge = new GaugeRow("—", 0, ThresholdLevel.Normal, false, "—", false);
        Assert.Equal("—", view.Title.Link);
        Assert.Equal(gauge, view.Core.Cpu);
        Assert.Equal(gauge, view.Core.Gpu);
        Assert.Equal(gauge with { Temperature = "" }, view.Core.Memory);
        Assert.Equal("—", view.Core.Load);
        Assert.Equal(ThresholdLevel.Normal, view.Core.LoadLevel);
        Assert.Equal(new Callout("CPU", "—", "—", false, false), view.Core.CpuCallout);
        Assert.Equal(new Callout("GPU", "—", "—", false, false), view.Core.GpuCallout);
        Assert.Equal(new Callout("MEMORY", "—", "—", false, false), view.Core.MemoryCallout);
        Assert.Equal(new Callout("LINK", "—", "—", false, false), view.Core.LinkCallout);
        Assert.Equal(new ClockPanel("12:34:56", "12월 15일 (화)", BarRow.Missing("CPU"), BarRow.Missing("MEM")), view.Clock);

        Assert.Equal(MetricHistory.Capacity, view.Diagnostics.Cpu.Points.Count);
        Assert.All(view.Diagnostics.Cpu.Points, point => Assert.Null(point));
        Assert.Empty(view.Diagnostics.Cores);
        Assert.Equal(BarRow.Missing("GPU"), view.Diagnostics.Gpu);
        Assert.Equal(BarRow.Missing("VRAM"), view.Diagnostics.Vram);
        Assert.Equal(BarRow.Missing("CPU TEMP"), view.Diagnostics.CpuTemperature);
        Assert.Equal(BarRow.Missing("GPU TEMP"), view.Diagnostics.GpuTemperature);
        Assert.Equal(ViewList.Of(BarRow.Missing("DISK")), view.Diagnostics.Disks);
        Assert.Null(view.Diagnostics.MoreDisks);

        Assert.Equal("—", view.Network.Link);
        Assert.Equal("—", view.Network.DownRate);
        Assert.Equal("—", view.Network.UpRate);
        Assert.Equal("—", view.Network.Address);
        Assert.Equal("—", view.Network.Ping);
        Assert.Equal("100.0 KB/s", view.Network.Scale);

        Assert.Equal(new ThermalPanel(ViewList.Of(new LabelValue("—", "")), null, false), view.Thermal);
        Assert.Equal(new MediaPanel("", null, "—", "", null, false, 0, "", "", false), view.Media);
        Assert.Equal(new WindowPanel("—", "", false), view.ActiveWindow);
        Assert.Equal(new ProcessesPanel(ViewList.Of(new ProcessRow("—", "", 0)), false), view.Processes);
    }

    [Fact]
    public void The_core_shows_usage_temperature_and_the_load_level()
    {
        Publish(MetricKeys.CpuTotal, 23.0);
        Publish(MetricKeys.Gpu, new GpuUsage("Card", 85.0, 3 * GiB, 12 * GiB));
        Publish(MetricKeys.Memory, new MemoryUsage(32 * GiB, 8 * GiB));
        PublishSensors(cpu: 57.6, gpu: 61.2);

        var core = Build().Core;

        Assert.Equal(new GaugeRow("23%", 0.23, ThresholdLevel.Normal, false, "58°", false), core.Cpu);
        Assert.Equal(new GaugeRow("85%", 0.85, ThresholdLevel.Warn, false, "61°", false), core.Gpu);
        Assert.Equal(new GaugeRow("25%", 0.25, ThresholdLevel.Normal, false, "", false), core.Memory);
        Assert.Equal("HIGH", core.Load);
        Assert.Equal(ThresholdLevel.Warn, core.LoadLevel);
        Assert.Equal(new Callout("CPU", "23%", "58°", false, false), core.CpuCallout);
        Assert.Equal(new Callout("GPU", "85%", "61°", false, false), core.GpuCallout);
        Assert.Equal(new Callout("MEMORY", "25%", "8.0 / 32.0 GB", false, false), core.MemoryCallout);
    }

    [Theory]
    [InlineData(79.9, "NORMAL", ThresholdLevel.Normal)]
    [InlineData(80.0, "HIGH", ThresholdLevel.Warn)]
    [InlineData(94.9, "HIGH", ThresholdLevel.Warn)]
    [InlineData(95.0, "CRITICAL", ThresholdLevel.Critical)]
    public void The_load_level_changes_at_the_thresholds(double cpu, string word, ThresholdLevel level)
    {
        Publish(MetricKeys.CpuTotal, cpu);

        var view = Build();

        Assert.Equal(word, view.Core.Load);
        Assert.Equal(level, view.Core.LoadLevel);
        Assert.Equal(level, view.Core.Cpu.Level);
        Assert.Equal(level, view.Clock.Cpu.Level);
    }

    [Fact]
    public void A_failed_reading_is_left_out_of_the_load_level()
    {
        Publish(MetricKeys.CpuTotal, 99.0, Now.AddSeconds(-1));
        Fail(MetricKeys.CpuTotal);
        Publish(MetricKeys.Memory, new MemoryUsage(32 * GiB, 8 * GiB));

        var core = Build().Core;

        Assert.Equal("—", core.Cpu.Percent);
        Assert.Equal("NORMAL", core.Load);
    }

    [Fact]
    public void A_reading_older_than_three_intervals_is_dimmed()
    {
        var old = Now.AddSeconds(-3.5);
        Publish(MetricKeys.CpuTotal, 23.0, old);
        Publish(MetricKeys.CpuCores, new[] { 10.0, 20.0 }, old);
        PublishNetwork(time: old);

        var view = Build();

        Assert.True(view.Core.Cpu.IsStale);
        Assert.True(view.Core.CpuCallout.IsStale);
        Assert.True(view.Clock.Cpu.IsStale);
        Assert.True(view.Diagnostics.CoresAreStale);
        Assert.True(view.Title.LinkIsStale);
        Assert.True(view.Network.IsStale);
        Assert.True(view.Core.LinkCallout.IsStale);
    }

    [Fact]
    public void The_clock_panel_repeats_cpu_and_memory_as_bars()
    {
        Publish(MetricKeys.CpuTotal, 96.0);
        Publish(MetricKeys.Memory, new MemoryUsage(32 * GiB, 16 * GiB));

        var clock = Build().Clock;

        Assert.Equal(new BarRow("CPU", "96%", 0.96, ThresholdLevel.Critical, false), clock.Cpu);
        Assert.Equal(new BarRow("MEM", "50%", 0.5, ThresholdLevel.Normal, false), clock.Memory);
    }

    [Fact]
    public void Each_logical_processor_gets_a_bar()
    {
        Publish(MetricKeys.CpuCores, new[] { 0.0, 25.0, 50.0, 150.0, -10.0, double.NaN });

        var diagnostics = Build().Diagnostics;

        Assert.Equal(ViewList.Of(0.0, 0.25, 0.5, 1.0, 0.0, 0.0), diagnostics.Cores);
        Assert.False(diagnostics.CoresAreStale);
    }

    [Fact]
    public void More_logical_processors_than_fit_are_cut()
    {
        Publish(MetricKeys.CpuCores, Enumerable.Repeat(50.0, 96).ToArray());

        Assert.Equal(64, FullscreenPresenter.MaxCores);
        Assert.Equal(FullscreenPresenter.MaxCores, Build().Diagnostics.Cores.Count);
    }

    [Fact]
    public void The_cpu_graph_comes_from_the_history()
    {
        Publish(MetricKeys.CpuTotal, 40.0);
        _history.Record(_store, Now);

        var points = Build().Diagnostics.Cpu.Points;

        Assert.Equal(MetricHistory.Capacity, points.Count);
        Assert.Equal(0.4, points[points.Count - 1]);
        Assert.Null(points[points.Count - 2]);
    }

    [Fact]
    public void Gpu_and_vram_are_shown_as_bars()
    {
        Publish(MetricKeys.Gpu, new GpuUsage("Card", 96.0, 3 * GiB, 12 * GiB));

        var diagnostics = Build().Diagnostics;

        Assert.Equal(new BarRow("GPU", "96%", 0.96, ThresholdLevel.Critical, false), diagnostics.Gpu);
        Assert.Equal(new BarRow("VRAM", "3.0 / 12.0 GB", 0.25, ThresholdLevel.Normal, false), diagnostics.Vram);
    }

    [Fact]
    public void Vram_of_an_unknown_size_is_a_dash()
    {
        Publish(MetricKeys.Gpu, new GpuUsage("Card", 10.0, 0, 0));

        Assert.Equal(BarRow.Missing("VRAM"), Build().Diagnostics.Vram);
    }

    [Fact]
    public void Temperature_bars_run_from_zero_to_a_hundred_degrees()
    {
        PublishSensors(cpu: 58.0, gpu: 120.0);

        var diagnostics = Build().Diagnostics;

        Assert.Equal(new BarRow("CPU TEMP", "58°", 0.58, ThresholdLevel.Normal, false), diagnostics.CpuTemperature);
        Assert.Equal(new BarRow("GPU TEMP", "120°", 1.0, ThresholdLevel.Normal, false), diagnostics.GpuTemperature);
    }

    [Fact]
    public void A_sensor_the_helper_did_not_send_is_a_dash()
    {
        PublishSensors(cpu: null, gpu: 61.0);

        var view = Build();

        Assert.Equal(BarRow.Missing("CPU TEMP"), view.Diagnostics.CpuTemperature);
        Assert.Equal("—", view.Core.CpuCallout.Detail);
        Assert.Equal("61°", view.Core.GpuCallout.Detail);
    }

    [Fact]
    public void Drives_show_used_and_total_size()
    {
        Publish<IReadOnlyList<DiskUsage>>(MetricKeys.Disks, new[]
        {
            new DiskUsage("C:", 931L * (long)GiB, 519L * (long)GiB),
            new DiskUsage("D:", 100L * (long)GiB, 100L * (long)GiB),
        });

        var diagnostics = Build().Diagnostics;

        Assert.Equal(2, diagnostics.Disks.Count);
        Assert.Equal("C:", diagnostics.Disks[0].Label);
        Assert.Equal("412 / 931 GB", diagnostics.Disks[0].Value);
        Assert.Equal(412.0 / 931, diagnostics.Disks[0].Fraction, 9);
        Assert.Equal(ThresholdLevel.Normal, diagnostics.Disks[0].Level);
        Assert.Equal(new BarRow("D:", "0.0 / 100 GB", 0, ThresholdLevel.Normal, false), diagnostics.Disks[1]);
        Assert.Null(diagnostics.MoreDisks);
    }

    [Theory]
    [InlineData(4, null)]
    [InlineData(5, "외 1개")]
    [InlineData(7, "외 3개")]
    public void Only_four_drives_fit(int count, string? more)
    {
        var disks = Enumerable.Range(0, count).Select(index => new DiskUsage($"{(char)('C' + index)}:", 1000, 500)).ToArray();
        Publish<IReadOnlyList<DiskUsage>>(MetricKeys.Disks, disks);

        var diagnostics = Build().Diagnostics;

        Assert.Equal(4, FullscreenPresenter.DiskRows);
        Assert.Equal(new[] { "C:", "D:", "E:", "F:" }, diagnostics.Disks.Select(row => row.Label));
        Assert.Equal(more, diagnostics.MoreDisks);
    }

    [Fact]
    public void A_pc_without_fixed_drives_has_no_drive_rows()
    {
        Publish<IReadOnlyList<DiskUsage>>(MetricKeys.Disks, Array.Empty<DiskUsage>());

        Assert.Empty(Build().Diagnostics.Disks);
    }

    [Fact]
    public void The_network_panel_shows_rates_address_and_ping()
    {
        PublishNetwork();
        Publish(MetricKeys.Ping, 11.6);

        var view = Build();

        Assert.Equal("ONLINE", view.Network.Link);
        Assert.Equal("2.1 MB/s", view.Network.DownRate);
        Assert.Equal("1.5 KB/s", view.Network.UpRate);
        Assert.Equal("192.0.2.10", view.Network.Address);
        Assert.Equal("12 ms", view.Network.Ping);
        Assert.False(view.Network.IsStale);
        Assert.False(view.Network.PingIsStale);
        Assert.Equal(new Callout("LINK", "ONLINE", "12 ms", false, false), view.Core.LinkCallout);
    }

    [Fact]
    public void Without_a_connection_everything_about_the_network_is_offline()
    {
        PublishNetwork(connected: false);
        Publish(MetricKeys.Ping, 11.6);

        var view = Build();

        Assert.Equal("OFFLINE", view.Title.Link);
        Assert.Equal("OFFLINE", view.Network.Link);
        Assert.Equal("—", view.Network.DownRate);
        Assert.Equal("—", view.Network.UpRate);
        Assert.Equal("—", view.Network.Address);
        Assert.Equal("—", view.Network.Ping);
        Assert.Equal(new Callout("LINK", "OFFLINE", "—", false, false), view.Core.LinkCallout);
    }

    [Fact]
    public void A_failed_or_old_ping_is_shown_as_such()
    {
        PublishNetwork();
        Publish(MetricKeys.Ping, 20.0, Now.AddSeconds(-16));

        var old = Build();
        Assert.Equal("20 ms", old.Network.Ping);
        Assert.True(old.Network.PingIsStale);
        Assert.True(old.Core.LinkCallout.DetailIsStale);

        Fail(MetricKeys.Ping);
        var failed = Build();
        Assert.Equal("—", failed.Network.Ping);
        Assert.False(failed.Network.PingIsStale);
    }

    [Fact]
    public void The_network_graph_shares_one_scale_for_both_lines()
    {
        Publish(MetricKeys.Network, new NetworkState(true, "Ethernet", "192.0.2.10", 2 * 1024 * 1024, 1024 * 1024));
        _history.Record(_store, Now);

        var network = Build().Network;

        Assert.Equal("2.0 MB/s", network.Scale);
        Assert.Equal(1.0, network.Down.Points[MetricHistory.Capacity - 1]);
        Assert.Equal(0.5, network.Up.Points[MetricHistory.Capacity - 1]);
    }

    [Fact]
    public void Temperatures_come_before_fans_in_the_thermal_list()
    {
        PublishSensors(50, 60, new[] { Temp(1, 57.6), Temp(2, 41.0) }, new[] { Fan(1, 1234.4) });

        var thermal = Build().Thermal;

        Assert.Equal(
            ViewList.Of(new LabelValue("온도 1", "58°"), new LabelValue("온도 2", "41°"), new LabelValue("팬 1", "1234 RPM")),
            thermal.Rows);
        Assert.Null(thermal.More);
        Assert.False(thermal.IsStale);
    }

    [Theory]
    [InlineData(8, 8, null)]
    [InlineData(9, 7, "외 2개")]
    [InlineData(12, 7, "외 5개")]
    public void A_thermal_list_that_does_not_fit_ends_with_a_count(int sensors, int shown, string? more)
    {
        PublishSensors(50, 60, Enumerable.Range(1, sensors - 1).Select(number => Temp(number, 40)).ToArray(), new[] { Fan(1, 900) });

        var thermal = Build().Thermal;

        Assert.Equal(8, FullscreenPresenter.ThermalRows);
        Assert.Equal(shown, thermal.Rows.Count);
        Assert.Equal(more, thermal.More);
        Assert.Equal("온도 1", thermal.Rows[0].Label);
    }

    [Fact]
    public void A_lost_helper_leaves_one_dash_in_the_thermal_list()
    {
        PublishSensors(50, 60, new[] { Temp(1, 57.6) }, new[] { Fan(1, 1200) }, Now.AddSeconds(-2));
        Fail(MetricKeys.Sensors);

        var view = Build();

        Assert.Equal(new ThermalPanel(ViewList.Of(new LabelValue("—", "")), null, false), view.Thermal);
        Assert.Equal(BarRow.Missing("CPU TEMP"), view.Diagnostics.CpuTemperature);
        Assert.Equal(BarRow.Missing("GPU TEMP"), view.Diagnostics.GpuTemperature);
        Assert.Equal("—", view.Core.CpuCallout.Detail);
        Assert.Equal("—", view.Core.GpuCallout.Detail);
    }

    [Fact]
    public void A_helper_with_nothing_to_show_leaves_one_dash_too()
    {
        PublishSensors(null, null);

        Assert.Equal(ViewList.Of(new LabelValue("—", "")), Build().Thermal.Rows);
    }

    [Fact]
    public void Old_sensor_values_are_dimmed()
    {
        PublishSensors(50, 60, new[] { Temp(1, 57.6) }, time: Now.AddSeconds(-7));

        var view = Build();

        Assert.True(view.Thermal.IsStale);
        Assert.True(view.Diagnostics.CpuTemperature.IsStale);
        Assert.True(view.Core.CpuCallout.DetailIsStale);
    }

    [Fact]
    public void Media_shows_the_track_and_where_it_is_now()
    {
        var artwork = new byte[] { 1, 2, 3 };
        var timeline = new MediaTimeline(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(220), Now.AddSeconds(-24), 1);
        Publish(MetricKeys.Media, Track(playing: true, timeline, artwork));

        var media = Build().Media;

        Assert.Equal("PLAYING", media.Status);
        Assert.Null(media.Notice);
        Assert.Equal("곡 이름", media.Title);
        Assert.Equal("가수", media.Artist);
        Assert.Same(artwork, media.Artwork);
        Assert.True(media.HasProgress);
        Assert.Equal(84.0 / 220, media.Fraction, 9);
        Assert.Equal("1:24", media.Position);
        Assert.Equal("3:40", media.Duration);
        Assert.False(media.IsStale);
    }

    [Fact]
    public void Paused_media_stays_where_it_was()
    {
        var timeline = new MediaTimeline(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(220), Now.AddSeconds(-24), 1);
        Publish(MetricKeys.Media, Track(playing: false, timeline));

        var media = Build().Media;

        Assert.Equal("PAUSED", media.Status);
        Assert.Equal("1:00", media.Position);
    }

    [Fact]
    public void Media_without_a_length_hides_the_progress_bar()
    {
        Publish(MetricKeys.Media, Track());

        var media = Build().Media;

        Assert.False(media.HasProgress);
        Assert.Equal(0, media.Fraction);
        Assert.Equal("", media.Position);
        Assert.Equal("", media.Duration);
        Assert.Null(media.Artwork);
        Assert.Equal("곡 이름", media.Title);
    }

    [Fact]
    public void No_media_is_said_in_words()
    {
        Publish(MetricKeys.Media, MediaInfo.None);

        Assert.Equal(new MediaPanel("", "재생 중인 미디어 없음", "", "", null, false, 0, "", "", false), Build().Media);
    }

    [Fact]
    public void The_media_bar_moves_with_the_clock_between_readings()
    {
        var timeline = new MediaTimeline(TimeSpan.Zero, TimeSpan.FromSeconds(100), Now, 1);
        Publish(MetricKeys.Media, Track(playing: true, timeline));

        Assert.Equal("0:00", Build().Media.Position);
        Assert.Equal("0:01", Build(now: Now.AddSeconds(1)).Media.Position);
        Assert.Equal(0.02, Build(now: Now.AddSeconds(2)).Media.Fraction, 9);
    }

    [Fact]
    public void Without_a_calendar_address_the_schedule_says_so()
    {
        PublishAgenda(Now, Event("회의", 14, 15));

        var schedule = Build(agendaConfigured: false).Schedule;

        Assert.Equal("일정 주소 없음", schedule.Notice);
        Assert.Empty(schedule.Blocks);
        Assert.Empty(schedule.Lines);
        Assert.Null(schedule.AllDay);
    }

    [Fact]
    public void A_schedule_that_was_never_received_is_a_dash()
    {
        var schedule = Build(agendaConfigured: true).Schedule;

        Assert.Null(schedule.Notice);
        Assert.Empty(schedule.Blocks);
        Assert.Equal(ViewList.Of("—"), schedule.Lines);
        Assert.Equal((12 * 3600 + 34 * 60 + 56) / 86400.0, schedule.Now, 9);
    }

    [Fact]
    public void The_schedule_shows_the_day_and_the_next_three_events()
    {
        PublishAgenda(
            Now,
            new AgendaItem("연차", At(0), At(0).AddDays(1), true),
            Event("아침 회의", 9, 10),
            Event("점심", 12, 13),
            Event("검토", 15, 16),
            Event("저녁", 18, 19),
            Event("운동", 21, 22));

        var schedule = Build(agendaConfigured: true).Schedule;

        Assert.Null(schedule.Notice);
        Assert.Equal(5, schedule.Blocks.Count);
        Assert.Equal(new TimeBlock(0.375, 10.0 / 24), schedule.Blocks[0]);
        Assert.Equal("종일 연차", schedule.AllDay);
        Assert.Equal(ViewList.Of("12:00 점심", "15:00 검토", "18:00 저녁"), schedule.Lines);
        Assert.Null(schedule.ReceivedAt);
        Assert.False(schedule.IsDimmed);
        Assert.Equal(3, FullscreenPresenter.AgendaRows);
    }

    [Fact]
    public void Several_all_day_events_are_counted()
    {
        PublishAgenda(
            Now,
            new AgendaItem("연차", At(0), At(0).AddDays(1), true),
            new AgendaItem("출장", At(0).AddDays(-1), At(0).AddDays(2), true),
            new AgendaItem("기념일", At(0), At(0).AddDays(1), true));

        Assert.Equal("종일 연차 외 2개", Build(agendaConfigured: true).Schedule.AllDay);
    }

    [Fact]
    public void A_day_with_nothing_left_keeps_the_timeline_and_says_so()
    {
        PublishAgenda(Now, Event("아침 회의", 9, 10));

        var schedule = Build(agendaConfigured: true).Schedule;

        Assert.Single(schedule.Blocks);
        Assert.Equal(ViewList.Of("일정 없음"), schedule.Lines);
        Assert.Null(schedule.AllDay);
    }

    [Fact]
    public void A_failed_calendar_download_keeps_the_last_schedule_dimmed()
    {
        PublishAgenda(At(12, 20), Event("검토", 15, 16));
        Fail(MetricKeys.Agenda, At(12, 30));

        var schedule = Build(agendaConfigured: true).Schedule;

        Assert.Equal(ViewList.Of("15:00 검토"), schedule.Lines);
        Assert.Equal("12:20 받음", schedule.ReceivedAt);
        Assert.True(schedule.IsDimmed);
    }

    [Fact]
    public void An_old_schedule_is_dimmed_without_a_time()
    {
        PublishAgenda(At(12, 0), Event("검토", 15, 16));

        var schedule = Build(agendaConfigured: true).Schedule;

        Assert.Null(schedule.ReceivedAt);
        Assert.True(schedule.IsDimmed);
    }

    [Fact]
    public void Without_coordinates_the_weather_says_so_and_hides_the_credit()
    {
        PublishWeather(Now);

        var weather = Build(weatherConfigured: false).Weather;

        Assert.Equal(new WeatherPanel("좌표 없음", "", "", ViewList<ForecastCell>.Empty, null, null, false), weather);
    }

    [Fact]
    public void Weather_that_was_never_received_is_a_dash_with_the_credit()
    {
        var weather = Build(weatherConfigured: true).Weather;

        Assert.Equal(
            new WeatherPanel(null, "—", "", ViewList<ForecastCell>.Empty, "Weather data by Open-Meteo.com", null, false),
            weather);
    }

    [Fact]
    public void Weather_shows_now_and_the_next_six_hours()
    {
        PublishWeather(Now, hours: 8);

        var weather = Build(weatherConfigured: true).Weather;

        Assert.Null(weather.Notice);
        Assert.Equal("5°", weather.Temperature);
        Assert.Equal("흐림", weather.Description);
        Assert.Equal(6, weather.Hours.Count);
        Assert.Equal(new ForecastCell("12시", "5°"), weather.Hours[0]);
        Assert.Equal(new ForecastCell("17시", "10°"), weather.Hours[5]);
        Assert.Equal("Weather data by Open-Meteo.com", weather.Attribution);
        Assert.Null(weather.ReceivedAt);
        Assert.False(weather.IsDimmed);
    }

    [Fact]
    public void Forecast_hours_are_written_in_the_time_zone_of_the_screen()
    {
        Publish(
            MetricKeys.Weather,
            new WeatherReport(Now, 5, 0, new[] { new HourlyForecast(new DateTimeOffset(2026, 12, 15, 4, 0, 0, TimeSpan.Zero), 6, 0) }));

        Assert.Equal(new ForecastCell("13시", "6°"), Assert.Single(Build(weatherConfigured: true).Weather.Hours));
    }

    [Fact]
    public void A_failed_weather_download_keeps_the_last_report_dimmed()
    {
        PublishWeather(At(12, 20));
        Fail(MetricKeys.Weather, At(12, 30));

        var weather = Build(weatherConfigured: true).Weather;

        Assert.Equal("5°", weather.Temperature);
        Assert.Equal("12:20 받음", weather.ReceivedAt);
        Assert.True(weather.IsDimmed);
    }

    [Fact]
    public void Old_weather_is_dimmed_without_a_time()
    {
        PublishWeather(At(11, 40));

        var weather = Build(weatherConfigured: true).Weather;

        Assert.Null(weather.ReceivedAt);
        Assert.True(weather.IsDimmed);
    }

    [Fact]
    public void The_window_used_before_opening_is_shown_on_one_line()
    {
        Publish(MetricKeys.ActiveWindow, new ActiveWindow("보고서\r\n초안.txt - 메모장", "notepad"));

        Assert.Equal(new WindowPanel("보고서  초안.txt - 메모장", "notepad", false), Build().ActiveWindow);
    }

    [Fact]
    public void No_window_before_opening_is_a_dash()
    {
        Publish(MetricKeys.ActiveWindow, ActiveWindow.None);

        Assert.Equal(new WindowPanel("—", "", false), Build().ActiveWindow);
    }

    [Fact]
    public void A_window_without_a_title_still_names_its_process()
    {
        Publish(MetricKeys.ActiveWindow, new ActiveWindow("", "explorer"));

        Assert.Equal(new WindowPanel("—", "explorer", false), Build().ActiveWindow);
    }

    [Fact]
    public void Text_from_other_programs_is_cut_to_a_limit()
    {
        Publish(MetricKeys.ActiveWindow, new ActiveWindow(new string('가', 500), "notepad"));

        Assert.Equal(200, FullscreenPresenter.MaxTextLength);
        Assert.Equal(FullscreenPresenter.MaxTextLength, Build().ActiveWindow.Title.Length);
    }

    [Fact]
    public void Processes_are_listed_by_cpu_with_bars_scaled_to_the_largest()
    {
        Publish<IReadOnlyList<ProcessUsage>>(MetricKeys.Processes, new[]
        {
            new ProcessUsage(1, "small", 3.0),
            new ProcessUsage(2, "large", 12.0),
            new ProcessUsage(3, "middle", 6.0),
        });

        var processes = Build().Processes;

        Assert.Equal(
            ViewList.Of(
                new ProcessRow("large", "12.0%", 1.0),
                new ProcessRow("middle", "6.0%", 0.5),
                new ProcessRow("small", "3.0%", 0.25)),
            processes.Rows);
        Assert.False(processes.IsStale);
    }

    [Fact]
    public void Only_five_processes_are_listed()
    {
        var all = Enumerable.Range(1, 8).Select(number => new ProcessUsage(number, $"p{number}", number)).ToArray();
        Publish<IReadOnlyList<ProcessUsage>>(MetricKeys.Processes, all);

        var rows = Build().Processes.Rows;

        Assert.Equal(5, FullscreenPresenter.ProcessRows);
        Assert.Equal(new[] { "p8", "p7", "p6", "p5", "p4" }, rows.Select(row => row.Name));
    }

    [Fact]
    public void Idle_processes_have_empty_bars()
    {
        Publish<IReadOnlyList<ProcessUsage>>(MetricKeys.Processes, new[] { new ProcessUsage(1, "idle", 0), new ProcessUsage(2, "odd", double.NaN) });

        var rows = Build().Processes.Rows;

        Assert.All(rows, row => Assert.Equal(0, row.Fraction));
        Assert.All(rows, row => Assert.Equal("0.0%", row.Percent));
    }

    [Fact]
    public void The_controls_name_the_configured_hotkey_and_escape()
    {
        var controls = Build(hotkey: "Ctrl+Alt+J").Controls;

        Assert.Equal(new ControlRow("Ctrl+Alt+J", "열기 · 닫기", false), controls.Hotkey);
        Assert.Equal(new ControlRow("Esc", "닫기", false), controls.Escape);
    }

    [Fact]
    public void A_hotkey_that_could_not_be_registered_is_dimmed()
    {
        var controls = Build(hotkey: "Win+E", hotkeyRegistered: false).Controls;

        Assert.Equal(new ControlRow("Win+E", "사용할 수 없음", true), controls.Hotkey);
        Assert.Equal(new ControlRow("Esc", "닫기", false), controls.Escape);
    }

    [Fact]
    public void Views_built_from_the_same_values_are_equal()
    {
        Publish(MetricKeys.CpuTotal, 23.0);
        Publish(MetricKeys.CpuCores, new[] { 10.0, 20.0 });
        PublishNetwork();
        PublishSensors(50, 60, new[] { Temp(1, 57.6) }, new[] { Fan(1, 1200) });
        PublishAgenda(Now, Event("검토", 15, 16));
        PublishWeather(Now);
        Publish(MetricKeys.Media, Track(artwork: new byte[] { 1 }));
        Publish<IReadOnlyList<ProcessUsage>>(MetricKeys.Processes, new[] { new ProcessUsage(1, "p", 1) });
        _history.Record(_store, Now);

        var first = Build(agendaConfigured: true, weatherConfigured: true);
        var second = Build(agendaConfigured: true, weatherConfigured: true);
        var later = Build(agendaConfigured: true, weatherConfigured: true, now: Now.AddSeconds(1));

        Assert.Equal(first, second);
        Assert.NotEqual(first, later);
        Assert.Equal(first.Diagnostics, later.Diagnostics);
        Assert.Equal(first.Thermal, later.Thermal);
        Assert.Equal(first.Media, later.Media);
        Assert.NotEqual(first.Clock, later.Clock);
    }
}
