using System.Net;
using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;
using WinHud.Core.Online;

namespace WinHud.Core.Tests.Online;

public class AgendaSourceTests
{
    private static readonly TimeSpan KstOffset = TimeSpan.FromHours(9);
    private static readonly TimeZoneInfo Kst = TimeZoneInfo.CreateCustomTimeZone("KST", KstOffset, "KST", "KST");
    private static readonly Uri Address = new("https://calendar.example.test/published/calendar.ics");

    // 2026-12-15 12:00 KST.
    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Noon);
    private readonly SnapshotStore _store = new();
    private HttpStatusCode _status = HttpStatusCode.OK;

    private StubHandler NewHandler() => new(_ => new HttpResponseMessage(_status)
    {
        Content = new StringContent(StubHandler.Fixture("outlook-calendar.ics")),
    });

    private AgendaSource NewSource(StubHandler handler) =>
        new(new CalendarClient(new HttpClient(handler)), Address, Kst, _store, _time);

    [Fact]
    public void Is_the_agenda_item_polled_every_ten_minutes()
    {
        var source = NewSource(NewHandler());

        Assert.Equal("agenda", source.Name);
        Assert.Equal(MetricKeys.Agenda.Name, source.Name);
        Assert.Equal(TimeSpan.FromMinutes(10), source.Interval);
    }

    [Fact]
    public async Task Poll_publishes_the_events_of_today()
    {
        var handler = NewHandler();

        await NewSource(handler).PollAsync(CancellationToken.None);

        Assert.True(_store.TryGetLatest(MetricKeys.Agenda, out var reading));
        Assert.True(reading.IsOk);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(
            new[] { "휴가", "밤샘 배포", "주간 점검", "회의", "UTC 일정" },
            reading.Value!.Select(item => item.Title));
        Assert.Equal(Address, Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task Today_is_the_day_in_the_given_time_zone()
    {
        // 2026-12-15 16:30 UTC는 한국 시간으로 12월 16일 01:30이다.
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 15, 16, 30, 0, TimeSpan.Zero));

        await NewSource(NewHandler()).PollAsync(CancellationToken.None);

        Assert.True(_store.TryGetLatest(MetricKeys.Agenda, out var reading));
        Assert.Equal(new[] { "내일 일정" }, reading.Value!.Select(item => item.Title));
    }

    [Fact]
    public async Task A_failed_download_keeps_the_last_events()
    {
        var source = NewSource(NewHandler());
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe(source.Name);
        await scheduler.TickAsync();

        _status = HttpStatusCode.NotFound;
        _time.Advance(TimeSpan.FromMinutes(10));
        await scheduler.TickAsync();

        Assert.True(_store.TryGetLatest(MetricKeys.Agenda, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
        Assert.True(_store.TryGetLastOk(MetricKeys.Agenda, out var lastOk));
        Assert.Equal(Noon, lastOk.Time);
        Assert.Equal(5, lastOk.Value!.Count);
    }

    [Fact]
    public async Task The_scheduler_polls_again_after_ten_minutes()
    {
        var handler = NewHandler();
        var source = NewSource(handler);
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe(source.Name);

        await scheduler.TickAsync();
        _time.Advance(TimeSpan.FromMinutes(9));
        await scheduler.TickAsync();
        Assert.Single(handler.Requests);

        _time.Advance(TimeSpan.FromMinutes(1));
        await scheduler.TickAsync();
        Assert.Equal(2, handler.Requests.Count);
    }
}
