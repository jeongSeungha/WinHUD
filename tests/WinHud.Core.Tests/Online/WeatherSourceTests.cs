using System.Net;
using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;
using WinHud.Core.Online;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Online;

public class WeatherSourceTests
{
    private static readonly WeatherLocation Seoul = new(37.5665, 126.978);

    // 2026-12-15 12:00 KST.
    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Noon);
    private readonly SnapshotStore _store = new();
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string _body = StubHandler.Fixture("openmeteo-forecast.json");

    private StubHandler NewHandler() => new(_ => new HttpResponseMessage(_status)
    {
        Content = new StringContent(_body),
    });

    private WeatherSource NewSource(StubHandler handler) =>
        new(new WeatherClient(new HttpClient(handler)), Seoul, _store, _time);

    [Fact]
    public void Is_the_weather_item_polled_every_fifteen_minutes()
    {
        var source = NewSource(NewHandler());

        Assert.Equal("weather", source.Name);
        Assert.Equal(MetricKeys.Weather.Name, source.Name);
        Assert.Equal(TimeSpan.FromMinutes(15), source.Interval);
    }

    [Fact]
    public async Task Poll_publishes_the_current_weather_and_the_forecast()
    {
        var handler = NewHandler();

        await NewSource(handler).PollAsync(CancellationToken.None);

        Assert.True(_store.TryGetLatest(MetricKeys.Weather, out var reading));
        Assert.True(reading.IsOk);
        Assert.Equal(Noon, reading.Time);
        Assert.Equal(5.0, reading.Value!.TemperatureC);
        Assert.Equal(3, reading.Value.WeatherCode);
        Assert.Equal(6, reading.Value.Hourly.Count);
        Assert.Equal(WeatherClient.BuildUri(Seoul.Latitude, Seoul.Longitude), Assert.Single(handler.Requests));
    }

    [Fact]
    public async Task A_failed_download_keeps_the_last_report()
    {
        var source = NewSource(NewHandler());
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe(source.Name);
        await scheduler.TickAsync();

        _status = HttpStatusCode.ServiceUnavailable;
        _time.Advance(TimeSpan.FromMinutes(15));
        await scheduler.TickAsync();

        Assert.True(_store.TryGetLatest(MetricKeys.Weather, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
        Assert.True(_store.TryGetLastOk(MetricKeys.Weather, out var lastOk));
        Assert.Equal(Noon, lastOk.Time);
        Assert.Equal(5.0, lastOk.Value!.TemperatureC);
    }

    [Fact]
    public async Task An_unexpected_response_is_a_failure()
    {
        _body = "{}";
        var source = NewSource(NewHandler());
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe(source.Name);

        await scheduler.TickAsync();

        Assert.True(_store.TryGetLatest(MetricKeys.Weather, out var latest));
        Assert.Equal(ReadingStatus.Failed, latest.Status);
        Assert.False(_store.TryGetLastOk(MetricKeys.Weather, out _));
    }

    [Fact]
    public async Task The_scheduler_polls_again_after_fifteen_minutes()
    {
        var handler = NewHandler();
        var source = NewSource(handler);
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe(source.Name);

        await scheduler.TickAsync();
        _time.Advance(TimeSpan.FromMinutes(14));
        await scheduler.TickAsync();
        Assert.Single(handler.Requests);

        _time.Advance(TimeSpan.FromMinutes(1));
        await scheduler.TickAsync();
        Assert.Equal(2, handler.Requests.Count);
    }
}
