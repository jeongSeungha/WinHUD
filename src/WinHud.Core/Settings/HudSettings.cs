namespace WinHud.Core.Settings;

public enum OverlayEdge
{
    Right,
    Left,
}

/// <summary>오버레이의 형식(05 문서 14절). Compact는 내용 높이의 원형 게이지, Tall은 작업 영역 높이의 선 그래프다.</summary>
public enum OverlayLayout
{
    Compact,
    Tall,
}

/// <summary>MarginX는 작업 영역의 끝에서 띠까지의 거리다(WPF 단위).</summary>
public sealed record OverlaySettings(
    OverlayEdge Edge,
    int OffsetY,
    double Opacity,
    bool HideOnFullscreenApp,
    int MarginX,
    OverlayLayout Layout);

public sealed record FullscreenSettings(double Opacity);

public sealed record ThresholdSettings(double Warn, double Critical);

public sealed record WeatherLocation(double Latitude, double Longitude);

/// <summary>
/// 보여줄 센서의 조정. Labels는 센서 id에 붙일 이름이고, 이름을 붙인 센서는 항상 보인다.
/// Hidden은 숨길 센서의 id다.
/// </summary>
public sealed record SensorSettings(IReadOnlyDictionary<string, string> Labels, IReadOnlyList<string> Hidden)
{
    public const int MaxLabelLength = 32;

    public static SensorSettings None { get; } = new(new Dictionary<string, string>(), Array.Empty<string>());

    // 레코드는 컬렉션을 참조로 비교한다. 설정이 같은지는 내용으로 봐야 하므로 직접 비교한다.
    public bool Equals(SensorSettings? other) =>
        other is not null
        && Labels.Count == other.Labels.Count
        && Labels.All(label => other.Labels.TryGetValue(label.Key, out var name) && name == label.Value)
        && Hidden.SequenceEqual(other.Hidden);

    public override int GetHashCode() => HashCode.Combine(Labels.Count, Hidden.Count);
}

public sealed record HudSettings(
    OverlaySettings Overlay,
    FullscreenSettings Fullscreen,
    string Hotkey,
    ThresholdSettings Thresholds,
    WeatherLocation? Weather,
    string PingHost,
    SensorSettings Sensor)
{
    public static HudSettings Default { get; } = new(
        new OverlaySettings(OverlayEdge.Right, 120, 0.6, true, 12, OverlayLayout.Compact),
        new FullscreenSettings(0.75),
        "Ctrl+Alt+H",
        new ThresholdSettings(80, 95),
        null,
        "1.1.1.1",
        SensorSettings.None);
}

/// <summary>
/// 설정을 읽은 결과. FileUnreadable이면 파일 전체를 해석하지 못해 기본값을 쓴 것이고,
/// InvalidKeys에는 잘못되어 기본값으로 바뀐 항목의 이름이 들어 있다.
/// </summary>
public sealed record SettingsLoadResult(HudSettings Settings, bool FileUnreadable, IReadOnlyList<string> InvalidKeys);
