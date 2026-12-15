namespace WinHud.Core.Settings;

public enum OverlayEdge
{
    Right,
    Left,
}

public enum SensorDriver
{
    PawnIo,
    Hawk,
}

public sealed record OverlaySettings(OverlayEdge Edge, int OffsetY, double Opacity, bool HideOnFullscreenApp);

public sealed record FullscreenSettings(double Opacity);

public sealed record ThresholdSettings(double Warn, double Critical);

public sealed record WeatherLocation(double Latitude, double Longitude);

public sealed record HudSettings(
    OverlaySettings Overlay,
    FullscreenSettings Fullscreen,
    string Hotkey,
    ThresholdSettings Thresholds,
    WeatherLocation? Weather,
    string PingHost,
    SensorDriver SensorDriver)
{
    public static HudSettings Default { get; } = new(
        new OverlaySettings(OverlayEdge.Right, 120, 0.6, true),
        new FullscreenSettings(0.75),
        "Ctrl+Alt+H",
        new ThresholdSettings(80, 95),
        null,
        "1.1.1.1",
        SensorDriver.PawnIo);
}

/// <summary>
/// 설정을 읽은 결과. FileUnreadable이면 파일 전체를 해석하지 못해 기본값을 쓴 것이고,
/// InvalidKeys에는 잘못되어 기본값으로 바뀐 항목의 이름이 들어 있다.
/// </summary>
public sealed record SettingsLoadResult(HudSettings Settings, bool FileUnreadable, IReadOnlyList<string> InvalidKeys);
