using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Display;

public class OverlayPresenterTests
{
    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);

    // 2026-12-15는 화요일이다.
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 34, 56, Kst);

    private static readonly IReadOnlyDictionary<string, TimeSpan> Intervals = new Dictionary<string, TimeSpan>
    {
        [MetricKeys.CpuTotal.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Memory.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Gpu.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Network.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Sensors.Name] = TimeSpan.FromSeconds(2),
        [MetricKeys.Agenda.Name] = TimeSpan.FromMinutes(10),
    };

    private readonly SnapshotStore _store = new();

    private OverlayView Build(bool agendaConfigured = false, bool settingsUnreadable = false, DateTimeOffset? now = null) =>
        OverlayPresenter.Build(
            _store,
            new OverlayOptions(new ThresholdSettings(80, 95), Intervals, agendaConfigured, settingsUnreadable),
            now ?? Now);

    private void PublishCpu(double percent, DateTimeOffset? time = null) =>
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(percent, time ?? Now));

    private void PublishSensors(double? cpu, double? gpu, DateTimeOffset? time = null) =>
        _store.Publish(
            MetricKeys.Sensors,
            MetricReading<SensorPanel>.Ok(new SensorPanel(cpu, gpu, Array.Empty<SensorRow>(), Array.Empty<SensorRow>()), time ?? Now));

    private void PublishAgenda(DateTimeOffset received, params AgendaItem[] items) =>
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Ok(items, received));

    private static AgendaItem Event(string title, int startHour, int endHour) =>
        new(title, new DateTimeOffset(2026, 12, 15, startHour, 0, 0, Kst), new DateTimeOffset(2026, 12, 15, endHour, 0, 0, Kst), false);

    [Fact]
    public void Clock_and_date_follow_the_given_time()
    {
        var view = Build();

        Assert.Equal("12:34", view.Clock);
        Assert.Equal("12월 15일 (화)", view.Date);
    }

    [Theory]
    [InlineData(13, "12월 13일 (일)")]
    [InlineData(14, "12월 14일 (월)")]
    [InlineData(16, "12월 16일 (수)")]
    [InlineData(17, "12월 17일 (목)")]
    [InlineData(18, "12월 18일 (금)")]
    [InlineData(19, "12월 19일 (토)")]
    public void Date_names_the_day_of_the_week_in_korean(int day, string expected)
    {
        var view = Build(now: new DateTimeOffset(2026, 12, day, 0, 5, 0, Kst));

        Assert.Equal(expected, view.Date);
        Assert.Equal("00:05", view.Clock);
    }

    [Fact]
    public void An_empty_store_shows_dashes_and_empty_gauges()
    {
        var view = Build();

        var missing = new GaugeRow("—", 0, ThresholdLevel.Normal, false, "—", false);
        Assert.Equal(missing, view.Cpu);
        Assert.Equal(missing, view.Gpu);
        Assert.Equal(missing with { Temperature = "" }, view.Memory);
        Assert.Equal(new NetworkRow(null, "—", "—", false), view.Network);
        Assert.Equal(AgendaRow.Hidden, view.Agenda);
        Assert.Null(view.Warning);
    }

    [Theory]
    [InlineData(23.4, "23%", 0.234, ThresholdLevel.Normal)]
    [InlineData(79.9, "80%", 0.799, ThresholdLevel.Normal)]
    [InlineData(80.0, "80%", 0.8, ThresholdLevel.Warn)]
    [InlineData(95.0, "95%", 0.95, ThresholdLevel.Critical)]
    [InlineData(250.0, "100%", 1.0, ThresholdLevel.Critical)]
    [InlineData(-3.0, "0%", 0.0, ThresholdLevel.Normal)]
    public void Usage_becomes_text_a_gauge_fraction_and_a_level(double percent, string text, double fraction, ThresholdLevel level)
    {
        PublishCpu(percent);

        var row = Build().Cpu;

        Assert.Equal(text, row.Percent);
        Assert.Equal(fraction, row.Fraction, 6);
        Assert.Equal(level, row.Level);
        Assert.False(row.IsStale);
    }

    [Theory]
    [InlineData(3000, false)]
    [InlineData(3001, true)]
    public void A_value_older_than_three_intervals_is_stale(int ageMilliseconds, bool expected)
    {
        PublishCpu(40, Now.AddMilliseconds(-ageMilliseconds));

        Assert.Equal(expected, Build().Cpu.IsStale);
    }

    [Fact]
    public void A_failed_reading_shows_a_dash_even_after_a_good_one()
    {
        PublishCpu(40);
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Failed(Now));

        var row = Build().Cpu;

        Assert.Equal("—", row.Percent);
        Assert.Equal(0.0, row.Fraction);
        Assert.Equal(ThresholdLevel.Normal, row.Level);
    }

    [Fact]
    public void An_unsupported_item_shows_a_dash()
    {
        _store.Publish(MetricKeys.Gpu, MetricReading<GpuUsage>.Unsupported(Now));

        Assert.Equal("—", Build().Gpu.Percent);
    }

    [Fact]
    public void A_value_that_is_not_a_number_shows_a_dash()
    {
        PublishCpu(double.NaN);

        Assert.Equal("—", Build().Cpu.Percent);
    }

    [Fact]
    public void Gpu_and_memory_rows_use_their_usage_percent()
    {
        _store.Publish(MetricKeys.Gpu, MetricReading<GpuUsage>.Ok(new GpuUsage("GPU", 12.2, 1, 4), Now));
        _store.Publish(MetricKeys.Memory, MetricReading<MemoryUsage>.Ok(new MemoryUsage(16, 14), Now));

        var view = Build();

        Assert.Equal("12%", view.Gpu.Percent);
        Assert.Equal("88%", view.Memory.Percent);
        Assert.Equal(ThresholdLevel.Warn, view.Memory.Level);
        Assert.Equal("", view.Memory.Temperature);
    }

    [Fact]
    public void Temperatures_come_from_the_sensor_panel()
    {
        PublishSensors(cpu: 48.4, gpu: null);

        var view = Build();

        Assert.Equal("48°", view.Cpu.Temperature);
        Assert.Equal("—", view.Gpu.Temperature);
        Assert.False(view.Cpu.TemperatureIsStale);
    }

    [Fact]
    public void A_stale_temperature_does_not_make_the_usage_stale()
    {
        PublishCpu(40);
        PublishSensors(cpu: 48, gpu: 41, time: Now.AddSeconds(-7));

        var view = Build();

        Assert.True(view.Cpu.TemperatureIsStale);
        Assert.True(view.Gpu.TemperatureIsStale);
        Assert.False(view.Cpu.IsStale);
    }

    [Fact]
    public void Temperatures_are_dashes_when_the_helper_is_not_connected()
    {
        PublishSensors(cpu: 48, gpu: 41);
        _store.Publish(MetricKeys.Sensors, MetricReading<SensorPanel>.Failed(Now));

        var view = Build();

        Assert.Equal("—", view.Cpu.Temperature);
        Assert.Equal("—", view.Gpu.Temperature);
    }

    [Fact]
    public void Network_shows_both_rates_when_connected()
    {
        _store.Publish(
            MetricKeys.Network,
            MetricReading<NetworkState>.Ok(new NetworkState(true, "Ethernet", "192.0.2.10", 2202009.6, 1536), Now));

        Assert.Equal(new NetworkRow(null, "2.1 MB/s", "1.5 KB/s", false), Build().Network);
    }

    [Fact]
    public void Network_says_so_when_there_is_no_connection()
    {
        _store.Publish(MetricKeys.Network, MetricReading<NetworkState>.Ok(NetworkState.Disconnected, Now));

        Assert.Equal(new NetworkRow("연결 없음", "", "", false), Build().Network);
    }

    [Fact]
    public void The_agenda_row_is_hidden_without_a_calendar_address()
    {
        PublishAgenda(Now, Event("회의", 14, 15));

        Assert.Equal(AgendaRow.Hidden, Build(agendaConfigured: false).Agenda);
    }

    [Fact]
    public void The_agenda_row_is_a_dash_until_the_first_download()
    {
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Failed(Now));

        Assert.Equal(new AgendaRow(true, "—", null, false), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void The_agenda_row_shows_the_next_event_at_the_time_of_drawing()
    {
        PublishAgenda(Now, Event("주간 점검", 10, 11), Event("회의", 14, 15), Event("저녁", 18, 19));

        Assert.Equal(new AgendaRow(true, "14:00 회의", null, false), Build(agendaConfigured: true).Agenda);

        // 받은 뒤에 시간이 흐르면 같은 목록에서 다음 일정이 바뀐다.
        var later = new DateTimeOffset(2026, 12, 15, 15, 0, 0, Kst);
        Assert.Equal("18:00 저녁", Build(agendaConfigured: true, now: later).Agenda.Text);
    }

    [Fact]
    public void The_agenda_row_says_so_when_nothing_is_left_today()
    {
        PublishAgenda(Now, Event("주간 점검", 10, 11));

        Assert.Equal(new AgendaRow(true, "일정 없음", null, false), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void A_failed_download_dims_the_last_events_and_shows_when_they_arrived()
    {
        // 03:00 UTC는 한국 시간으로 12:00이다.
        PublishAgenda(new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero), Event("회의", 14, 15));
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Failed(Now));

        Assert.Equal(new AgendaRow(true, "14:00 회의", "12:00 받음", true), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void Events_that_were_not_refreshed_for_three_intervals_are_dimmed()
    {
        PublishAgenda(Now.AddMinutes(-31), Event("회의", 14, 15));

        Assert.Equal(new AgendaRow(true, "14:00 회의", null, true), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void An_event_title_is_kept_on_one_line()
    {
        PublishAgenda(Now, Event("회의\r\n2부", 14, 15), Event("", 16, 17));

        Assert.Equal("14:00 회의  2부", Build(agendaConfigured: true).Agenda.Text);

        var afterFirst = new DateTimeOffset(2026, 12, 15, 15, 30, 0, Kst);
        PublishAgenda(afterFirst, Event("", 16, 17));
        Assert.Equal("16:00", Build(agendaConfigured: true, now: afterFirst).Agenda.Text);
    }

    [Fact]
    public void A_warning_appears_when_the_settings_file_could_not_be_read()
    {
        Assert.Equal("설정 파일을 읽지 못함", Build(settingsUnreadable: true).Warning);
    }

    [Fact]
    public void The_same_state_gives_an_equal_view()
    {
        PublishCpu(40);
        PublishSensors(cpu: 48, gpu: 41);
        PublishAgenda(Now, Event("회의", 14, 15));

        Assert.Equal(Build(agendaConfigured: true), Build(agendaConfigured: true));
    }
}
