using System.Globalization;

namespace WinHud.Sources.Windows;

/// <summary>
/// GPU 성능 카운터의 이름과 인스턴스 이름 해석.
/// GPU Engine: pid_1124_luid_0x00000000_0x0000FB3B_phys_0_eng_0_engtype_3D
/// GPU Adapter Memory: luid_0x00000000_0x000074A2_phys_0
/// </summary>
internal static class GpuCounterNames
{
    public const string EngineCategory = "GPU Engine";
    public const string UtilizationCounter = "Utilization Percentage";
    public const string MemoryCategory = "GPU Adapter Memory";
    public const string DedicatedCounter = "Dedicated Usage";

    private const string LuidMarker = "luid_0x";
    private const string LowMarker = "_0x";
    private const string EngineMarker = "_eng_";

    /// <summary>인스턴스 이름에서 어댑터 번호를 꺼낸다. 16진수 두 토막(위 32비트, 아래 32비트)으로 적혀 있다.</summary>
    public static bool TryParseLuid(string instance, out long luid)
    {
        luid = 0;
        var text = instance.AsSpan();
        var start = text.IndexOf(LuidMarker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return false;
        }

        var rest = text[(start + LuidMarker.Length)..];
        var split = rest.IndexOf(LowMarker, StringComparison.OrdinalIgnoreCase);
        if (split <= 0)
        {
            return false;
        }

        var lowText = UpToUnderscore(rest[(split + LowMarker.Length)..]);
        if (!uint.TryParse(rest[..split], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var high)
            || !uint.TryParse(lowText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var low))
        {
            return false;
        }

        luid = ((long)high << 32) | low;
        return true;
    }

    /// <summary>GPU Engine 인스턴스 이름에서 어댑터 번호와 엔진 번호를 꺼낸다.</summary>
    public static bool TryParseEngine(string instance, out long luid, out int engine)
    {
        engine = 0;
        if (!TryParseLuid(instance, out luid))
        {
            return false;
        }

        var text = instance.AsSpan();
        var start = text.IndexOf(EngineMarker, StringComparison.OrdinalIgnoreCase);
        return start >= 0
            && int.TryParse(UpToUnderscore(text[(start + EngineMarker.Length)..]), NumberStyles.None, CultureInfo.InvariantCulture, out engine);
    }

    private static ReadOnlySpan<char> UpToUnderscore(ReadOnlySpan<char> text)
    {
        var end = text.IndexOf('_');
        return end < 0 ? text : text[..end];
    }
}
