using WinHud.Core.Settings;

namespace WinHud.Core.Display;

/// <summary>
/// 전체 화면 HUD의 코어에 적는 부하 단계(06 문서 5절). CPU·GPU·메모리의 사용률 가운데 가장 높은 단계다.
/// 온도는 색 기준이 없어서 넣지 않는다.
/// </summary>
public static class LoadStatus
{
    public const string Normal = "NORMAL";
    public const string High = "HIGH";
    public const string Critical = "CRITICAL";

    /// <summary>읽지 못한 값(null)은 건너뛴다. 읽은 값이 하나도 없으면 null이다.</summary>
    public static ThresholdLevel? Worst(ThresholdSettings thresholds, params double?[] usages)
    {
        ThresholdLevel? worst = null;
        foreach (var usage in usages)
        {
            if (usage is not { } percent || double.IsNaN(percent))
            {
                continue;
            }

            var level = Thresholds.Classify(percent, thresholds.Warn, thresholds.Critical);
            if (worst is not { } current || level > current)
            {
                worst = level;
            }
        }

        return worst;
    }

    /// <summary>단계를 화면에 적는 낱말. 단계를 모르면 "—"다.</summary>
    public static string Word(ThresholdLevel? level) => level switch
    {
        ThresholdLevel.Normal => Normal,
        ThresholdLevel.Warn => High,
        ThresholdLevel.Critical => Critical,
        _ => DisplayFormat.Missing,
    };
}
