using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App;

/// <summary>오버레이 창이 놓일 자리를 화면의 실제 픽셀로 계산한다(05 문서 5절).</summary>
internal static class OverlayGeometry
{
    /// <summary>
    /// window는 창의 지금 사각형이고 크기만 쓴다. scale은 창의 배율(100%가 1)이다.
    /// 설정의 offsetY와 marginX는 WPF의 단위라서 배율을 곱해 픽셀로 바꾼다.
    /// </summary>
    public static (int Left, int Top) Target(PixelRect workArea, PixelRect window, double scale, OverlaySettings settings)
    {
        var position = OverlayPlacement.Position(
            new ScreenRect(workArea.Left, workArea.Top, workArea.Right - workArea.Left, workArea.Bottom - workArea.Top),
            settings.Edge,
            settings.OffsetY * scale,
            settings.MarginX * scale,
            window.Right - window.Left,
            window.Bottom - window.Top);
        return ((int)Math.Round(position.Left), (int)Math.Round(position.Top));
    }

    /// <summary>창이 작업 영역을 벗어나지 않는지.</summary>
    public static bool IsInside(PixelRect workArea, PixelRect window) =>
        window.Left >= workArea.Left
        && window.Top >= workArea.Top
        && window.Right <= workArea.Right
        && window.Bottom <= workArea.Bottom;
}
