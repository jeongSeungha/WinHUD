namespace WinHud.Core.Display;

/// <summary>
/// 전체 화면 HUD의 배치를 화면 크기에 맞추는 비율(06 문서 5절). 배치는 2560×1440을 기준으로 짜고,
/// 화면이 그와 다르면 같은 비율로 줄이거나 늘려 가운데에 둔다. OffsetX와 OffsetY는 배치의 왼쪽 위가 놓이는 자리다.
/// </summary>
public readonly record struct ScreenFit(double Scale, double OffsetX, double OffsetY)
{
    public const double ReferenceWidth = 2560;
    public const double ReferenceHeight = 1440;

    /// <summary>양쪽 기둥의 너비.</summary>
    public const double ColumnWidth = 480;

    /// <summary>아래에 비워 두는 높이. 작업 표시줄이 비치는 자리다.</summary>
    public const double BottomGap = 48;

    /// <summary>width와 height는 창의 크기다. 크기를 알 수 없으면 기준 그대로 둔다.</summary>
    public static ScreenFit For(double width, double height)
    {
        if (!(width > 0) || !(height > 0) || double.IsInfinity(width) || double.IsInfinity(height))
        {
            return new ScreenFit(1, 0, 0);
        }

        var scale = Math.Min(width / ReferenceWidth, height / ReferenceHeight);
        return new ScreenFit(scale, (width - (ReferenceWidth * scale)) / 2, (height - (ReferenceHeight * scale)) / 2);
    }
}
