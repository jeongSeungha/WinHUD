using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App;

/// <summary>오버레이 창이 놓일 자리를 화면의 실제 픽셀로 계산한다(05 문서 5절).</summary>
internal static class OverlayGeometry
{
    /// <summary>
    /// 창이 놓일 왼쪽 위와 높이. window는 창의 지금 사각형이고 폭을 쓴다. scale은 창의 배율(100%가 1)이다.
    /// 설정의 offsetY와 marginX, 긴 형식의 최소 높이는 WPF의 단위라서 배율을 곱해 픽셀로 바꾼다.
    /// 짧은 형식은 높이가 내용에 맞춰 정해지므로 창의 지금 높이를 그대로 쓴다(Height가 null).
    /// </summary>
    public static (int Left, int Top, int? Height) Target(PixelRect workArea, PixelRect window, double scale, OverlaySettings settings)
    {
        var area = new ScreenRect(workArea.Left, workArea.Top, workArea.Right - workArea.Left, workArea.Bottom - workArea.Top);
        int? height = settings.Layout == OverlayLayout.Tall
            ? (int)Math.Round(OverlayPlacement.TallHeight(area, settings.OffsetY * scale, TallPanel.MinimumHeight * scale))
            : null;

        var position = OverlayPlacement.Position(
            area,
            settings.Edge,
            settings.OffsetY * scale,
            settings.MarginX * scale,
            window.Right - window.Left,
            height ?? window.Bottom - window.Top);
        return ((int)Math.Round(position.Left), (int)Math.Round(position.Top), height);
    }

    /// <summary>창이 작업 영역을 벗어나지 않는지.</summary>
    public static bool IsInside(PixelRect workArea, PixelRect window) =>
        window.Left >= workArea.Left
        && window.Top >= workArea.Top
        && window.Right <= workArea.Right
        && window.Bottom <= workArea.Bottom;
}
