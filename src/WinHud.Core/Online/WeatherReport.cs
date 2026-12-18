namespace WinHud.Core.Online;

public sealed record HourlyForecast(DateTimeOffset Time, double TemperatureC, int WeatherCode);

public sealed record WeatherReport(DateTimeOffset Time, double TemperatureC, int WeatherCode, IReadOnlyList<HourlyForecast> Hourly);

/// <summary>WMO 날씨 코드를 화면에 쓸 한국어 설명으로 바꾼다.</summary>
public static class WeatherCodes
{
    public static string Describe(int code) => code switch
    {
        0 => "맑음",
        1 => "대체로 맑음",
        2 => "구름 조금",
        3 => "흐림",
        45 or 48 => "안개",
        51 or 53 or 55 or 56 or 57 => "이슬비",
        61 or 63 or 65 or 66 or 67 => "비",
        71 or 73 or 75 or 77 => "눈",
        80 or 81 or 82 => "소나기",
        85 or 86 => "소낙눈",
        95 or 96 or 99 => "뇌우",
        _ => "알 수 없음",
    };
}
