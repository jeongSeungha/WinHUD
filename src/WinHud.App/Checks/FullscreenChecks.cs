using System.Globalization;
using WinHud.App.Pipeline;
using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.App.Checks;

/// <summary>전체 화면 창을 한 번 본 것. 좌표는 화면의 실제 픽셀이다.</summary>
internal sealed record FullscreenWindowLook(bool IsVisible, PixelRect Window, PixelRect Monitor, bool IsTopmost, bool IsForeground)
{
    /// <summary>주 모니터의 사각형과 같은지. 작업 표시줄이 있는 자리까지 덮는다.</summary>
    public bool CoversMonitor => Window == Monitor;
}

/// <summary>
/// 돌고 있는 HUD의 전체 화면 쪽을 한 번 본 것. Window와 Frames는 창이 아직 한 번도 뜨지 않았으면 null이다.
/// Frames는 마지막으로 연 뒤로 그린 프레임의 통계다. MaxFps가 null이면 프레임 상한이 없다.
/// </summary>
internal sealed record FullscreenLook(
    bool IsOpen,
    FullscreenWindowLook? Window,
    bool HotkeyRegistered,
    bool WeatherConfigured,
    int? MaxFps,
    FrameSummary? Frames);

/// <summary>
/// check --fullscreen이 HUD를 돌리는 동안 본 것을 모은 것(06 문서 8절).
/// Opened: 전체 화면 HUD가 열렸는지. ClosedEarly: 정한 시간이 되기 전에 닫혔는지.
/// OpenLooks: 열려 있는 동안 본 횟수. MisplacedLooks: 그 가운데 창이 주 모니터의 사각형과 같지 않던 횟수.
/// NotTopmostLooks: 항상 위가 걸려 있지 않던 횟수. BecameForeground: 한 번이라도 활성 창이었는지.
/// OverlayShownLooks: 열려 있는 동안 오버레이가 보인 횟수.
/// WrongSourceLooks: 열려 있는 동안 읽는 항목이 기대한 것과 다르던 횟수. Subscribed는 그때(없었으면 마지막에) 읽던 수집기다.
/// OverlayBackSeconds, SourcesBackSeconds: 닫은 뒤 오버레이가 다시 보이고 읽는 항목이 오버레이의 것으로 돌아올 때까지의 시간.
/// 3초 안에 돌아오지 않았으면 null이다.
/// MissingValues: 닫기 직전에 정상이 아니던 값. Frames: 처음 3초를 뺀 프레임의 통계.
/// </summary>
internal sealed record FullscreenObservation(
    bool Opened,
    bool ClosedEarly,
    int OpenLooks,
    int MisplacedLooks,
    int NotTopmostLooks,
    bool BecameForeground,
    int OverlayShownLooks,
    int WrongSourceLooks,
    IReadOnlyList<string> Subscribed,
    IReadOnlyList<string> ExpectedSubscribed,
    double? OverlayBackSeconds,
    double? SourcesBackSeconds,
    IReadOnlyList<string> MissingValues,
    FrameSummary Frames,
    bool HotkeyRegistered);

/// <summary>본 것이 설계대로인지 본다(06 문서 8절의 표). 문제가 하나도 없어야 통과다.</summary>
internal static class FullscreenChecks
{
    /// <summary>닫은 뒤 오버레이와 읽는 항목이 되돌아와야 하는 시간.</summary>
    public static readonly TimeSpan RestoreLimit = TimeSpan.FromSeconds(3);

    /// <summary>
    /// 그 범위에서 읽고 있어야 하는 수집기(06 문서 4절의 표). 일정 수집기는 일정 주소가 있을 때만,
    /// 날씨 수집기는 설정에 좌표가 있을 때만 있다.
    /// </summary>
    public static IReadOnlyList<string> Expected(CollectMode mode, bool agendaConfigured, bool weatherConfigured) =>
        HudPipeline.SourcesFor(mode)
            .Where(name => (name != MetricKeys.Agenda.Name || agendaConfigured) && (name != MetricKeys.Weather.Name || weatherConfigured))
            .ToArray();

    /// <summary>
    /// smoke는 자동 빌드용이다. 창의 크기, 오버레이, 읽는 항목만 판정한다. 자동 빌드 기계는 그래픽카드 없이 그리고,
    /// 사람이 앞에 없어서 창이 활성이 되지 않을 수 있다. 활성 창이 어떻게 바뀌는지를 믿을 수 없으므로
    /// 일찍 닫혔는지도 판정하지 않는다.
    /// </summary>
    public static IReadOnlyList<string> Problems(FullscreenObservation seen, bool smoke)
    {
        var problems = new List<string>();
        if (!seen.Opened)
        {
            // 열리지 않았으면 나머지는 볼 것이 없다.
            problems.Add("fullscreen: did not open");
            return problems;
        }

        if (seen.ClosedEarly && !smoke)
        {
            problems.Add("fullscreen: closed before the time was up");
        }

        if (seen.MisplacedLooks > 0)
        {
            problems.Add($"window: not the primary monitor's rectangle in {seen.MisplacedLooks} looks");
        }

        if (!smoke)
        {
            if (seen.NotTopmostLooks > 0)
            {
                problems.Add("window: topmost is not set");
            }

            if (!seen.BecameForeground)
            {
                problems.Add("window: never became the foreground window");
            }
        }

        if (seen.OverlayShownLooks > 0)
        {
            problems.Add($"overlay: shown in {seen.OverlayShownLooks} looks while the full-screen HUD was open");
        }

        if (seen.OverlayBackSeconds is null)
        {
            problems.Add("overlay: not back within 3 seconds of closing");
        }

        if (seen.WrongSourceLooks > 0)
        {
            problems.Add(
                $"sources: reading [{OverlayChecks.Join(seen.Subscribed)}] instead of [{OverlayChecks.Join(seen.ExpectedSubscribed)}] "
                + $"in {seen.WrongSourceLooks} looks");
        }

        if (seen.SourcesBackSeconds is null)
        {
            problems.Add("sources: not back to the overlay's within 3 seconds of closing");
        }

        if (smoke)
        {
            return problems;
        }

        foreach (var name in seen.MissingValues)
        {
            problems.Add($"values: no {name}");
        }

        var frames = seen.Frames;
        if (frames.Frames < 2)
        {
            problems.Add("frames: not measured");
        }
        else
        {
            if (frames.AverageFps < frames.TargetFps - FrameSummary.AverageSlack)
            {
                var floor = (frames.TargetFps - FrameSummary.AverageSlack).ToString("0.#", CultureInfo.InvariantCulture);
                problems.Add($"frames: the average is below {floor} fps");
            }

            if (frames.SlowFramePercent > FrameSummary.MaxSlowFramePercent)
            {
                var slow = FrameStats.SlowIntervalMs(frames.TargetFps).ToString("0.#", CultureInfo.InvariantCulture);
                problems.Add($"frames: more than 1% took longer than {slow} ms");
            }
        }

        if (!seen.HotkeyRegistered)
        {
            problems.Add("hotkey: not registered");
        }

        return problems;
    }
}
