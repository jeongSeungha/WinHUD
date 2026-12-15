using System.Globalization;
using System.Net;
using WinHud.Core.Online;

namespace WinHud.Core.Tests.Online;

public class WeatherClientTests
{
    private const string ExpectedUri =
        "https://api.open-meteo.com/v1/forecast?latitude=37.5665&longitude=126.978"
        + "&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code&forecast_hours=6&timezone=auto";

    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);

    [Fact]
    public void Saved_response_is_parsed()
    {
        var report = WeatherClient.Parse(StubHandler.Fixture("openmeteo-forecast.json"));

        Assert.Equal(new DateTimeOffset(2026, 12, 15, 11, 15, 0, Kst), report.Time);
        Assert.Equal(5.0, report.TemperatureC);
        Assert.Equal(3, report.WeatherCode);
        Assert.Equal(6, report.Hourly.Count);
        Assert.Equal(new HourlyForecast(new DateTimeOffset(2026, 12, 15, 11, 0, 0, Kst), 4.9, 3), report.Hourly[0]);
        Assert.Equal(new HourlyForecast(new DateTimeOffset(2026, 12, 15, 16, 0, 0, Kst), 7.1, 2), report.Hourly[5]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":5.0,"weather_code":3}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"soon","temperature_2m":5.0,"weather_code":3},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":"cold","weather_code":3},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]}}""")]
    [InlineData("""{"utc_offset_seconds":32400,"current":{"time":"2026-12-15T11:15","temperature_2m":5.0,"weather_code":3},"hourly":{"time":["2026-12-15T11:00"],"temperature_2m":[],"weather_code":[3]}}""")]
    public void Unexpected_response_is_a_format_error(string json)
    {
        Assert.Throws<FormatException>(() => WeatherClient.Parse(json));
    }

    [Fact]
    public void Request_uri_uses_a_decimal_point_in_any_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            Assert.Equal(ExpectedUri, WeatherClient.BuildUri(37.5665, 126.978).AbsoluteUri);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public async Task Fetch_requests_the_forecast_and_returns_the_parsed_report()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(StubHandler.Fixture("openmeteo-forecast.json")),
        });
        var client = new WeatherClient(new HttpClient(handler));

        var report = await client.FetchAsync(37.5665, 126.978, CancellationToken.None);

        Assert.Equal(5.0, report.TemperatureC);
        var requested = Assert.Single(handler.Requests);
        Assert.Equal(ExpectedUri, requested!.AbsoluteUri);
    }

    [Fact]
    public async Task Fetch_surfaces_http_errors()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var client = new WeatherClient(new HttpClient(handler));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.FetchAsync(37.5665, 126.978, CancellationToken.None));
    }

    [Theory]
    [InlineData(0, "맑음")]
    [InlineData(2, "구름 조금")]
    [InlineData(3, "흐림")]
    [InlineData(48, "안개")]
    [InlineData(55, "이슬비")]
    [InlineData(63, "비")]
    [InlineData(75, "눈")]
    [InlineData(81, "소나기")]
    [InlineData(86, "소낙눈")]
    [InlineData(95, "뇌우")]
    [InlineData(1234, "알 수 없음")]
    public void Weather_code_has_a_korean_description(int code, string expected)
    {
        Assert.Equal(expected, WeatherCodes.Describe(code));
    }

    [Fact]
    public void Attribution_names_open_meteo()
    {
        Assert.Contains("Open-Meteo", WeatherClient.Attribution);
    }
}
