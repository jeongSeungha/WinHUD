namespace WinHud.Core.Display;

public enum ThresholdLevel
{
    Normal,
    Warn,
    Critical,
}

/// <summary>사용률을 경고 단계로 나눈다. 화면이 이 단계로 색을 고른다.</summary>
public static class Thresholds
{
    public static ThresholdLevel Classify(double percent, double warn, double critical)
    {
        if (percent >= critical)
        {
            return ThresholdLevel.Critical;
        }

        return percent >= warn ? ThresholdLevel.Warn : ThresholdLevel.Normal;
    }
}
