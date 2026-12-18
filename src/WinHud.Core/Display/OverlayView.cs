using WinHud.Core.Settings;

namespace WinHud.Core.Display;

/// <summary>
/// 게이지가 있는 한 줄(CPU, GPU, 메모리)에 그릴 것. Fraction은 게이지가 찬 비율(0~1)이고 값이 없으면 0이다.
/// Temperature는 온도가 없는 줄(메모리)에서는 빈 글자다.
/// </summary>
public sealed record GaugeRow(
    string Percent,
    double Fraction,
    ThresholdLevel Level,
    bool IsStale,
    string Temperature,
    bool TemperatureIsStale);

/// <summary>네트워크 줄. Notice가 있으면 속도 대신 그 글자를 보인다.</summary>
public sealed record NetworkRow(string? Notice, string Down, string Up, bool IsStale);

/// <summary>다음 일정 줄. ReceivedAt은 마지막 조회가 실패했을 때 덧붙이는, 마지막으로 받은 시각이다.</summary>
public sealed record AgendaRow(bool IsVisible, string Text, string? ReceivedAt, bool IsDimmed)
{
    /// <summary>일정 주소가 없어서 줄을 감춘다.</summary>
    public static AgendaRow Hidden { get; } = new(false, "", null, false);
}

/// <summary>
/// 오버레이에 그릴 것 한 벌. 창은 이것을 그리기만 한다.
/// 값으로 비교되므로 창은 앞의 것과 달라진 부분만 바꾼다.
/// </summary>
public sealed record OverlayView(
    string Clock,
    string Date,
    GaugeRow Cpu,
    GaugeRow Gpu,
    GaugeRow Memory,
    NetworkRow Network,
    AgendaRow Agenda,
    string? Warning);

/// <summary>
/// 선 그래프 하나(05 문서 14.4절). Points는 MetricHistory.Capacity개이고 오래된 것이 앞이다.
/// 값은 0~1로 맞춘 높이이고 null은 선을 잇지 않는 빈 칸이다.
/// </summary>
public sealed record GraphLine(IReadOnlyList<double?> Points)
{
    // 레코드는 목록을 참조로 비교한다. 화면이 같은지는 내용으로 봐야 하므로 직접 비교한다.
    public bool Equals(GraphLine? other) => other is not null && Points.SequenceEqual(other.Points);

    public override int GetHashCode() => Points.Count;
}

/// <summary>
/// 긴 형식의 오늘 일정 칸(05 문서 14.3절). Lines는 들어가는 만큼의 일정이고,
/// More는 다 못 넣었을 때 마지막 줄에 쓰는 "외 N개"다. ReceivedAt과 IsDimmed는 AgendaRow와 같다.
/// </summary>
public sealed record AgendaList(bool IsVisible, IReadOnlyList<string> Lines, string? More, string? ReceivedAt, bool IsDimmed)
{
    /// <summary>일정 주소가 없어서 칸을 감춘다.</summary>
    public static AgendaList Hidden { get; } = new(false, Array.Empty<string>(), null, null, false);

    public bool Equals(AgendaList? other) =>
        other is not null
        && IsVisible == other.IsVisible
        && Lines.SequenceEqual(other.Lines)
        && More == other.More
        && ReceivedAt == other.ReceivedAt
        && IsDimmed == other.IsDimmed;

    public override int GetHashCode() => HashCode.Combine(IsVisible, Lines.Count, More, ReceivedAt, IsDimmed);
}

/// <summary>
/// 긴 형식에 그릴 것 한 벌(05 문서 14.3절). Basics는 짧은 형식과 같은 줄들(시계, 게이지 줄의 글자와 색, 네트워크, 경고)이다.
/// 메모리 막대는 Basics.Memory.Fraction을 쓴다. NetworkScale은 네트워크 그래프의 맨 위가 뜻하는 속도다.
/// </summary>
public sealed record TallView(
    OverlayView Basics,
    GraphLine Cpu,
    GraphLine Gpu,
    GraphLine Memory,
    GraphLine NetworkDown,
    GraphLine NetworkUp,
    string NetworkScale,
    AgendaList Agenda);

/// <summary>
/// 오버레이에 그릴 것을 만들 때 저장소 말고 더 알아야 하는 것.
/// Intervals는 항목 이름별 주기이고 오래된 값을 가리는 데 쓴다. 여기에 없는 항목은 오래됐다고 보지 않는다.
/// </summary>
public sealed record OverlayOptions(
    ThresholdSettings Thresholds,
    IReadOnlyDictionary<string, TimeSpan> Intervals,
    bool AgendaConfigured,
    bool SettingsUnreadable);
