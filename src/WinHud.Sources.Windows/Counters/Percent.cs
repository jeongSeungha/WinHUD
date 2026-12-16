namespace WinHud.Sources.Windows;

internal static class Percent
{
    /// <summary>0~100으로 자른다. 숫자가 아니면 0이다.</summary>
    public static double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 100.0) : 0.0;
}
