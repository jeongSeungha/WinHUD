using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Display;

public class TallViewTests
{
    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 34, 56, Kst);

    private static readonly IReadOnlyDictionary<string, TimeSpan> Intervals = new Dictionary<string, TimeSpan>
    {
        [MetricKeys.CpuTotal.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Network.Name] = TimeSpan.FromSeconds(1),
        [MetricKeys.Agenda.Name] = TimeSpan.FromMinutes(10),
    };

    private readonly SnapshotStore _store = new();
    private readonly MetricHistory _history = new();

    private static OverlayOptions Options(bool agendaConfigured) =>
        new(new ThresholdSettings(80, 95), Intervals, agendaConfigured, false);

    private TallView Build(bool agendaConfigured = false, int agendaLines = 5, DateTimeOffset? now = null) =>
        OverlayPresenter.BuildTall(_store, _history, Options(agendaConfigured), now ?? Now, agendaLines);

    private void Record(int secondsBeforeNow, double cpu, double down = 0, double up = 0)
    {
        var time = Now.AddSeconds(-secondsBeforeNow);
        _store.Publish(MetricKeys.CpuTotal, MetricReading<double>.Ok(cpu, time));
        _store.Publish(MetricKeys.Network, MetricReading<NetworkState>.Ok(new NetworkState(true, "Ethernet", "192.0.2.10", down, up), time));
        _history.Record(_store, time);
    }

    private void PublishAgenda(DateTimeOffset received, params AgendaItem[] items) =>
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Ok(items, received));

    private static AgendaItem Event(string title, int startHour, int endHour) =>
        new(title, new DateTimeOffset(2026, 12, 15, startHour, 0, 0, Kst), new DateTimeOffset(2026, 12, 15, endHour, 0, 0, Kst), false);

    [Fact]
    public void The_rows_shared_with_the_compact_overlay_are_the_same()
    {
        Record(0, 40);
        _store.Publish(MetricKeys.Sensors, MetricReading<SensorPanel>.Ok(new SensorPanel(48, 41, Array.Empty<SensorRow>(), Array.Empty<SensorRow>()), Now));

        var tall = Build();

        Assert.Equal(OverlayPresenter.Build(_store, Options(false), Now), tall.Basics);
    }

    [Fact]
    public void Every_graph_has_one_point_per_second_of_the_last_two_minutes()
    {
        var view = Build();

        foreach (var graph in new[] { view.Cpu, view.Gpu, view.Memory, view.NetworkDown, view.NetworkUp })
        {
            Assert.Equal(MetricHistory.Capacity, graph.Points.Count);
            Assert.All(graph.Points, point => Assert.Null(point));
        }
    }

    [Theory]
    [InlineData(50.0, 0.5)]
    [InlineData(0.0, 0.0)]
    [InlineData(100.0, 1.0)]
    [InlineData(250.0, 1.0)]
    [InlineData(-3.0, 0.0)]
    public void Usage_graphs_run_from_zero_to_one_hundred_percent(double percent, double expected)
    {
        Record(0, percent);

        Assert.Equal(expected, Build().Cpu.Points[^1]!.Value, 6);
    }

    [Fact]
    public void Gaps_in_the_history_stay_gaps_in_the_graph()
    {
        Record(3, 20);
        Record(0, 40);

        var points = Build().Cpu.Points;

        Assert.Equal(0.2, points[^4]!.Value, 6);
        Assert.Null(points[^3]);
        Assert.Null(points[^2]);
        Assert.Equal(0.4, points[^1]!.Value, 6);
    }

    [Fact]
    public void A_quiet_network_is_drawn_against_the_lower_limit()
    {
        Record(0, 10, down: 10 * 1024, up: 5 * 1024);

        var view = Build();

        Assert.Equal(100 * 1024, OverlayPresenter.NetworkScaleFloor);
        Assert.Equal(0.1, view.NetworkDown.Points[^1]!.Value, 6);
        Assert.Equal(0.05, view.NetworkUp.Points[^1]!.Value, 6);
        Assert.Equal("100.0 KB/s", view.NetworkScale);
    }

    [Fact]
    public void A_busy_network_is_drawn_against_its_largest_value_in_the_window()
    {
        Record(2, 10, down: 1024 * 1024, up: 4 * 1024 * 1024);
        Record(1, 10, down: 2 * 1024 * 1024, up: 1024);
        Record(0, 10, down: 512 * 1024, up: 0);

        var view = Build();

        Assert.Equal(0.25, view.NetworkDown.Points[^3]!.Value, 6);
        Assert.Equal(1.0, view.NetworkUp.Points[^3]!.Value, 6);
        Assert.Equal(0.5, view.NetworkDown.Points[^2]!.Value, 6);
        Assert.Equal(0.125, view.NetworkDown.Points[^1]!.Value, 6);
        Assert.Equal(0.0, view.NetworkUp.Points[^1]!.Value, 6);
        Assert.Equal("4.0 MB/s", view.NetworkScale);
    }

    [Fact]
    public void Without_any_network_value_the_scale_is_the_lower_limit()
    {
        Assert.Equal("100.0 KB/s", Build().NetworkScale);
    }

    [Fact]
    public void The_agenda_list_is_hidden_without_a_calendar_address()
    {
        PublishAgenda(Now, Event("회의", 14, 15));

        Assert.False(Build(agendaConfigured: false).Agenda.IsVisible);
    }

    [Fact]
    public void The_agenda_list_is_a_dash_until_the_first_download()
    {
        Assert.Equal(new AgendaList(true, new[] { "—" }, null, null, false), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void The_agenda_list_says_so_when_nothing_is_left_today()
    {
        PublishAgenda(Now, Event("주간 점검", 10, 11));

        Assert.Equal(new AgendaList(true, new[] { "일정 없음" }, null, null, false), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void The_agenda_list_shows_the_remaining_events_in_order()
    {
        PublishAgenda(
            Now,
            Event("저녁", 18, 19),
            Event("주간 점검", 10, 11),
            Event("진행 중", 12, 13),
            Event("회의", 14, 15),
            new AgendaItem("휴가", new DateTimeOffset(2026, 12, 15, 0, 0, 0, Kst), new DateTimeOffset(2026, 12, 16, 0, 0, 0, Kst), true));

        var list = Build(agendaConfigured: true).Agenda;

        Assert.Equal(new[] { "12:00 진행 중", "14:00 회의", "18:00 저녁" }, list.Lines);
        Assert.Null(list.More);
    }

    [Fact]
    public void Events_that_do_not_fit_are_counted_on_the_last_line()
    {
        PublishAgenda(Now, Event("가", 13, 14), Event("나", 14, 15), Event("다", 15, 16), Event("라", 16, 17), Event("마", 17, 18));

        var list = Build(agendaConfigured: true, agendaLines: 3).Agenda;

        Assert.Equal(new[] { "13:00 가", "14:00 나" }, list.Lines);
        Assert.Equal("외 3개", list.More);
    }

    [Fact]
    public void Events_that_exactly_fit_need_no_count()
    {
        PublishAgenda(Now, Event("가", 13, 14), Event("나", 14, 15), Event("다", 15, 16));

        var list = Build(agendaConfigured: true, agendaLines: 3).Agenda;

        Assert.Equal(3, list.Lines.Count);
        Assert.Null(list.More);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-4)]
    public void At_least_one_event_and_the_count_are_shown(int agendaLines)
    {
        PublishAgenda(Now, Event("가", 13, 14), Event("나", 14, 15), Event("다", 15, 16));

        var list = Build(agendaConfigured: true, agendaLines: agendaLines).Agenda;

        Assert.Equal(new[] { "13:00 가" }, list.Lines);
        Assert.Equal("외 2개", list.More);
    }

    [Fact]
    public void A_failed_download_dims_the_list_and_shows_when_it_arrived()
    {
        PublishAgenda(new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero), Event("회의", 14, 15));
        _store.Publish(MetricKeys.Agenda, MetricReading<IReadOnlyList<AgendaItem>>.Failed(Now));

        Assert.Equal(new AgendaList(true, new[] { "14:00 회의" }, null, "12:00 받음", true), Build(agendaConfigured: true).Agenda);
    }

    [Fact]
    public void A_list_that_was_not_refreshed_for_three_intervals_is_dimmed()
    {
        PublishAgenda(Now.AddMinutes(-31), Event("회의", 14, 15));

        Assert.True(Build(agendaConfigured: true).Agenda.IsDimmed);
    }

    [Fact]
    public void The_same_state_gives_an_equal_view()
    {
        Record(1, 20, down: 2048, up: 1024);
        Record(0, 40, down: 4096, up: 512);
        PublishAgenda(Now, Event("회의", 14, 15), Event("저녁", 18, 19));

        Assert.Equal(Build(agendaConfigured: true), Build(agendaConfigured: true));
    }

    [Fact]
    public void A_new_point_gives_a_different_view()
    {
        Record(1, 20);
        var before = Build();
        Record(0, 40);

        Assert.NotEqual(before, Build());
    }
}
