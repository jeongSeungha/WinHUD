using System.Globalization;

namespace WinHud.Core.Display;

/// <summary>화면에 쓰는 문자열 형식.</summary>
public static class DisplayFormat
{
    public const string Missing = "—";

    private static readonly string[] RateUnits = { "B/s", "KB/s", "MB/s", "GB/s" };

    // DayOfWeek의 순서(일요일이 0)와 같다.
    private static readonly string[] DayNames = { "일", "월", "화", "수", "목", "금", "토" };

    /// <summary>24시간제의 시와 분. 주어진 시각의 시간대 그대로 적는다.</summary>
    public static string Clock(DateTimeOffset time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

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

    private static string Whole(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}
