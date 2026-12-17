using WinHud.App.Shell;
using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App.Checks;

/// <summary>
/// 오버레이 창을 한 번 본 것. 좌표는 화면의 실제 픽셀이다.
/// TargetWidth는 배율로 계산한 폭이다. TargetHeight는 긴 형식에서 계산한 높이이고 짧은 형식에서는 null이다(높이가 내용에 맞춰진다).
/// Margin은 설정의 overlay.marginX(WPF 단위)다.
/// </summary>
internal sealed record WindowLook(
    bool IsVisible,
    long ExStyle,
    PixelRect Window,
    PixelRect WorkArea,
    int TargetLeft,
    int TargetTop,
    int TargetWidth,
    int? TargetHeight,
    double Scale,
    OverlayLayout Layout,
    int Margin)
{
    /// <summary>계산한 자리와 폭(긴 형식은 높이까지)에 있는지.</summary>
    public bool IsAtTarget =>
        Window.Left == TargetLeft
        && Window.Top == TargetTop
        && Window.Right - Window.Left == TargetWidth
        && (TargetHeight is not { } height || Window.Bottom - Window.Top == height);
}

/// <summary>돌고 있는 HUD를 한 번 본 것. Window는 창이 아직 한 번도 뜨지 않았으면 null이다.</summary>
internal sealed record HudLook(
    WindowLook? Window,
    IReadOnlyList<string> Subscribed,
    bool SensorsConnected,
    int? SensorServerProcessId,
    bool AgendaConfigured);

/// <summary>
/// check 명령이 HUD를 돌리는 동안 본 것을 모은 것(05 문서 9절).
/// Looks: 1초에 한 번씩 본 횟수. VisibleLooks: 그 가운데 창이 보인 횟수.
/// MissingStyles: 창이 보이는 동안 한 번이라도 걸려 있지 않았던 확장 스타일.
/// MisplacedLooks: 창이 계산한 자리에 있지 않았던 횟수. OutsideLooks: 작업 영역을 벗어나 있던 횟수.
/// Subscribed: 끝날 때 읽고 있던 수집기. UnexpectedReadings: 오버레이에 없는데 값이 들어온 항목.
/// MissingValues: 끝날 때 정상이 아니던 값. CpuPercent: 앱과 도우미를 합친 평균 CPU 사용률(모든 논리 프로세서가 100%).
/// </summary>
internal sealed record OverlayObservation(
    int Looks,
    int VisibleLooks,
    long MissingStyles,
    int MisplacedLooks,
    int OutsideLooks,
    IReadOnlyList<string> Subscribed,
    IReadOnlyList<string> ExpectedSubscribed,
    IReadOnlyList<string> UnexpectedReadings,
    IReadOnlyList<string> MissingValues,
    double? CpuPercent);

/// <summary>본 것이 설계대로인지 본다. 문제가 하나도 없어야 통과다.</summary>
internal static class OverlayChecks
{
    /// <summary>창에 걸려 있어야 하는 확장 스타일과 그 이름.</summary>
    public static readonly IReadOnlyList<(long Style, string Name)> Styles = new[]
    {
        (User32.ExTransparent, "click-through"),
        (User32.ExNoActivate, "no-activate"),
        (User32.ExToolWindow, "tool-window"),
        (User32.ExTopmost, "topmost"),
    };

    public const long RequiredStyles = User32.ExTransparent | User32.ExNoActivate | User32.ExToolWindow | User32.ExTopmost;

    public const double CpuLimitPercent = 1.0;

    /// <summary>
    /// smoke는 자동 빌드용이다. 그래픽카드와 센서가 없는 기계라서 값과 CPU 사용률은 판정하지 않는다.
    /// </summary>
    public static IReadOnlyList<string> Problems(OverlayObservation seen, bool smoke)
    {
        var problems = new List<string>();
        if (seen.VisibleLooks == 0)
        {
            // 창을 보지 못했으면 나머지는 볼 것이 없다.
            problems.Add("window: never visible");
            return problems;
        }

        if (seen.VisibleLooks < seen.Looks)
        {
            problems.Add($"window: hidden in {seen.Looks - seen.VisibleLooks} of {seen.Looks} looks");
        }

        foreach (var (style, name) in Styles)
        {
            if ((seen.MissingStyles & style) != 0)
            {
                problems.Add($"window: {name} is not set");
            }
        }

        if (seen.MisplacedLooks > 0)
        {
            problems.Add($"window: not at the computed position in {seen.MisplacedLooks} looks");
        }

        if (seen.OutsideLooks > 0)
        {
            problems.Add($"window: outside the work area in {seen.OutsideLooks} looks");
        }

        if (!SameSet(seen.Subscribed, seen.ExpectedSubscribed))
        {
            problems.Add($"sources: reading [{Join(seen.Subscribed)}] instead of [{Join(seen.ExpectedSubscribed)}]");
        }

        if (seen.UnexpectedReadings.Count > 0)
        {
            problems.Add($"sources: read values the overlay does not show [{Join(seen.UnexpectedReadings)}]");
        }

        if (smoke)
        {
            return problems;
        }

        foreach (var name in seen.MissingValues)
        {
            problems.Add($"values: no {name}");
        }

        if (seen.CpuPercent is not { } cpu)
        {
            problems.Add("cpu: could not be measured");
        }
        else if (cpu >= CpuLimitPercent)
        {
            problems.Add("cpu: the app and the helper together use 1% or more");
        }

        return problems;
    }

    public static string Join(IEnumerable<string> names) => string.Join(", ", names);

    /// <summary>순서와 관계없이 같은 이름들인지.</summary>
    public static bool SameSet(IEnumerable<string> first, IEnumerable<string> second) =>
        first.Order(StringComparer.Ordinal).SequenceEqual(second.Order(StringComparer.Ordinal), StringComparer.Ordinal);
}
