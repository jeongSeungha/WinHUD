using System.Globalization;

namespace WinHud.Core.Display;

/// <summary>화면에 쓰는 문자열 형식.</summary>
public static class DisplayFormat
{
    public const string Missing = "—";

    private static readonly string[] RateUnits = { "B/s", "KB/s", "MB/s", "GB/s" };

    private static readonly string[] SizeUnits = { "B", "KB", "MB", "GB", "TB" };

    // DayOfWeek의 순서(일요일이 0)와 같다.
    private static readonly string[] DayNames = { "일", "월", "화", "수", "목", "금", "토" };

    /// <summary>24시간제의 시와 분. 주어진 시각의 시간대 그대로 적는다.</summary>
    public static string Clock(DateTimeOffset time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>초까지 적은 시계. 전체 화면에 쓴다.</summary>
    public static string ClockSeconds(DateTimeOffset time) => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>"13시" 모양의 시각. 예보의 칸에 쓴다.</summary>
    public static string Hour(DateTimeOffset time) => string.Create(CultureInfo.InvariantCulture, $"{time.Hour}시");

    /// <summary>"12월 15일 (화)" 모양의 날짜. PC의 언어 설정과 관계없이 같다.</summary>
    public static string Date(DateTimeOffset time) =>
        string.Create(CultureInfo.InvariantCulture, $"{time.Month}월 {time.Day}일 ({DayNames[(int)time.DayOfWeek]})");

    public static string Percent(double value) => Whole(value) + "%";

    public static string Temperature(double celsius) => Whole(celsius) + "°";

    public static string Rate(double bytesPerSecond)
    {
        var value = Math.Max(0, bytesPerSecond);
        var unit = 0;
        while (value >= 1023.5 && unit < RateUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = unit == 0 ? "0" : "0.0";
        return value.ToString(format, CultureInfo.InvariantCulture) + " " + RateUnits[unit];
    }

    /// <summary>소수 한 자리까지 적은 사용률. 프로세스처럼 값이 작은 것에 쓴다.</summary>
    public static string PercentFine(double value) =>
        Math.Max(0, value).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>"12 ms" 모양의 지연 시간.</summary>
    public static string Milliseconds(double value) => Whole(Math.Max(0, value)) + " ms";

    /// <summary>"1200 RPM" 모양의 팬 속도.</summary>
    public static string Rpm(double value) => Whole(Math.Max(0, value)) + " RPM";

    /// <summary>"13.1 / 31.9 GB" 모양의 사용량과 전체 크기. 단위는 전체 크기에 맞춘다.</summary>
    public static string Sizes(double usedBytes, double totalBytes)
    {
        var scale = 1.0;
        var unit = 0;
        while (Math.Max(0, totalBytes) / scale >= 1023.5 && unit < SizeUnits.Length - 1)
        {
            scale *= 1024;
            unit++;
        }

        return Amount(usedBytes / scale) + " / " + Amount(totalBytes / scale) + " " + SizeUnits[unit];
    }

    // 100 미만은 소수 한 자리, 그 이상은 정수로 적는다.
    private static string Amount(double value)
    {
        var shown = Math.Max(0, value);
        return shown.ToString(shown < 99.95 ? "0.0" : "0", CultureInfo.InvariantCulture);
    }

    private static string Whole(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}
