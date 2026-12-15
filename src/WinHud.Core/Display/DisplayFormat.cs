using System.Globalization;

namespace WinHud.Core.Display;

/// <summary>화면에 쓰는 문자열 형식.</summary>
public static class DisplayFormat
{
    public const string Missing = "—";

    private static readonly string[] RateUnits = { "B/s", "KB/s", "MB/s", "GB/s" };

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
