namespace WinHud.Core.Display;

/// <summary>픽셀 단위의 사각형. Windows가 알려 주는 창과 모니터의 자리다.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom);

/// <summary>
/// 활성 창에 대해 판정에 쓰는 것. Window는 창의 사각형, Monitor는 그 창이 있는 모니터의 사각형이다.
/// 창 제목은 여기에 없다. 판정에 쓰지 않는다.
/// </summary>
public sealed record ForegroundWindowInfo(PixelRect Window, PixelRect Monitor, string ClassName, bool IsOwnProcess);

/// <summary>다른 앱이 전체 화면인지 판정한다. 전체 화면이면 오버레이가 숨는다(설계 4절).</summary>
public static class FullscreenRule
{
    // 바탕 화면과 작업 표시줄 같은 셸의 창. 바탕 화면 창은 모니터 전체를 덮지만 전체 화면 앱이 아니다.
    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
    };

    /// <summary>
    /// 활성 창의 사각형이 그 창이 있는 모니터의 사각형과 같으면 전체 화면이다.
    /// 최대화한 창은 테두리만큼 모니터보다 커서 같지 않다. 활성 창이 없으면 null을 준다.
    /// </summary>
    public static bool IsFullscreenApp(ForegroundWindowInfo? foreground) =>
        foreground is not null
        && !foreground.IsOwnProcess
        && !ShellClasses.Contains(foreground.ClassName)
        && foreground.Window == foreground.Monitor;
}
