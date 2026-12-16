using WinHud.Core.Settings;

namespace WinHud.Core.Display;

/// <summary>화면 위의 사각형. 단위는 부르는 쪽이 정하고 한 가지로만 쓴다(픽셀이면 전부 픽셀).</summary>
public readonly record struct ScreenRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;

    public double Bottom => Top + Height;
}

/// <summary>창의 왼쪽 위 모서리가 놓일 자리.</summary>
public readonly record struct ScreenPoint(double Left, double Top);

/// <summary>오버레이 창을 작업 영역(모니터에서 작업 표시줄을 뺀 곳)의 어디에 둘지 정한다(설계 4절).</summary>
public static class OverlayPlacement
{
    /// <summary>오버레이 띠의 폭. WPF의 단위다.</summary>
    public const double Width = 200;

    /// <summary>
    /// 가로는 작업 영역의 한쪽 끝에서 marginX만큼 안쪽에 두고, 세로는 위에서 offsetY만큼 내린다.
    /// 아래로 넘치면 넘치지 않을 만큼 올리되 작업 영역의 위쪽보다 올라가지는 않는다.
    /// </summary>
    public static ScreenPoint Position(ScreenRect workArea, OverlayEdge edge, double offsetY, double marginX, double width, double height)
    {
        var left = edge == OverlayEdge.Left ? workArea.Left + marginX : workArea.Right - marginX - width;
        var top = workArea.Top + offsetY;
        if (top + height > workArea.Bottom)
        {
            top = workArea.Bottom - height;
        }

        if (top < workArea.Top)
        {
            top = workArea.Top;
        }

        return new ScreenPoint(left, top);
    }

    /// <summary>
    /// 긴 형식의 높이(05 문서 14.2절). 작업 영역의 높이에서 위아래로 offsetY씩 뺀다.
    /// 그보다 minimumHeight가 크면 minimumHeight다. 그때 넘치는 것은 Position이 올린다.
    /// </summary>
    public static double TallHeight(ScreenRect workArea, double offsetY, double minimumHeight) =>
        Math.Max(minimumHeight, workArea.Height - 2 * offsetY);
}
