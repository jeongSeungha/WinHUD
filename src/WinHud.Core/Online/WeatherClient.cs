using System.Globalization;
using System.Text.Json;

namespace WinHud.Core.Online;

/// <summary>Open-Meteo에서 현재 날씨와 시간별 예보를 받는다. 키가 필요 없고, 출처 표기가 이용 조건이다.</summary>
public sealed class WeatherClient
{
    public const string Attribution = "Weather data by Open-Meteo.com";

    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm";

    private readonly HttpClient _http;

    public WeatherClient(HttpClient http) => _http = http;

    public static Uri BuildUri(double latitude, double longitude)
    {
        var lat = latitude.ToString("0.####", CultureInfo.InvariantCulture);
        var lon = longitude.ToString("0.####", CultureInfo.InvariantCulture);
        return new Uri(
            "https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon
            + "&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code&forecast_hours=6&timezone=auto");
    }

    public async Task<WeatherReport> FetchAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(BuildUri(latitude, longitude), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return Parse(json);
    }

    public static WeatherReport Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var offset = TimeSpan.FromSeconds(root.GetProperty("utc_offset_seconds").GetInt32());

            var current = root.GetProperty("current");
            var time = ParseLocalTime(current.GetProperty("time").GetString(), offset);
            var temperature = current.GetProperty("temperature_2m").GetDouble();
            var code = current.GetProperty("weather_code").GetInt32();

            var hourly = root.GetProperty("hourly");
            var times = hourly.GetProperty("time");
            var temperatures = hourly.GetProperty("temperature_2m");
            var codes = hourly.GetProperty("weather_code");
            var count = times.GetArrayLength();
            if (temperatures.GetArrayLength() != count || codes.GetArrayLength() != count)
            {
                throw new FormatException("Hourly arrays differ in length.");
            }

            var forecasts = new List<HourlyForecast>(count);
            for (var i = 0; i < count; i++)
            {
                forecasts.Add(new HourlyForecast(
                    ParseLocalTime(times[i].GetString(), offset),
                    temperatures[i].GetDouble(),
                    codes[i].GetInt32()));
            }

            return new WeatherReport(time, temperature, code, forecasts);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            throw new FormatException("Unexpected Open-Meteo response.", ex);
        }
    }

    private static DateTimeOffset ParseLocalTime(string? text, TimeSpan offset)
    {
        if (text is null)
        {
            throw new FormatException("Missing time value.");
        }

        var local = DateTime.ParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None);
        return new DateTimeOffset(local, offset);
    }
}
