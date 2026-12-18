namespace WinHud.Core.Display;

/// <summary>
/// 이름, 값, 막대가 있는 한 줄. Fraction은 막대가 찬 비율(0~1)이고 값이 없으면 0이다.
/// </summary>
public sealed record BarRow(string Label, string Value, double Fraction, ThresholdLevel Level, bool IsStale)
{
    /// <summary>값을 읽지 못한 줄. 값은 "—"이고 막대는 비어 있다.</summary>
    public static BarRow Missing(string label) => new(label, DisplayFormat.Missing, 0, ThresholdLevel.Normal, false);
}

/// <summary>이름과 값이 있는 한 줄.</summary>
public sealed record LabelValue(string Label, string Value);

/// <summary>위 가운데의 제목. Link는 네트워크 연결 상태(ONLINE, OFFLINE, "—")이고 Warning은 설정 파일 경고다.</summary>
public sealed record TitleView(string Title, string Subtitle, string Link, bool LinkIsStale, string? Warning);

/// <summary>코어에서 뻗은 지시선 끝의 설명. Value는 큰 글자, Detail은 그 옆의 작은 글자다.</summary>
public sealed record Callout(string Title, string Value, string Detail, bool IsStale, bool DetailIsStale);

/// <summary>
/// 가운데의 코어. 세 링은 바깥부터 CPU, GPU, 메모리다. Load는 부하 단계의 낱말이고 읽은 값이 없으면 "—"다.
/// LoadLevel은 안쪽 원의 테두리와 낱말의 색을 정한다.
/// </summary>
public sealed record CoreView(
    GaugeRow Cpu,
    GaugeRow Gpu,
    GaugeRow Memory,
    string Load,
    ThresholdLevel LoadLevel,
    Callout CpuCallout,
    Callout GpuCallout,
    Callout MemoryCallout,
    Callout LinkCallout);

/// <summary>왼쪽 맨 위의 패널. 초까지 적은 시계, 날짜, CPU와 메모리의 막대.</summary>
public sealed record ClockPanel(string Time, string Date, BarRow Cpu, BarRow Memory);

/// <summary>
/// SYSTEM DIAGNOSTICS 패널. Cores는 논리 프로세서마다의 사용률(0~1)이고 읽지 못했으면 비어 있다.
/// Disks는 DiskRows개까지이고 MoreDisks는 다 못 넣었을 때의 "외 N개"다.
/// </summary>
public sealed record DiagnosticsPanel(
    GraphLine Cpu,
    ViewList<double> Cores,
    bool CoresAreStale,
    BarRow Gpu,
    BarRow Vram,
    BarRow CpuTemperature,
    BarRow GpuTemperature,
    ViewList<BarRow> Disks,
    string? MoreDisks);

/// <summary>NETWORK 패널. Scale은 그래프의 맨 위가 뜻하는 속도다. 연결이 없으면 속도, 주소, 핑이 "—"다.</summary>
public sealed record NetworkPanel(
    string Link,
    GraphLine Down,
    GraphLine Up,
    string Scale,
    string DownRate,
    string UpRate,
    string Address,
    string Ping,
    bool IsStale,
    bool PingIsStale);

/// <summary>THERMAL 패널. 도우미와 연결이 끊겼으면 Rows가 "—" 한 줄이다. More는 다 못 넣었을 때의 "외 N개"다.</summary>
public sealed record ThermalPanel(ViewList<LabelValue> Rows, string? More, bool IsStale);

/// <summary>
/// MEDIA 패널. Notice가 있으면 그 글자만 보인다(재생 중인 미디어 없음). Artwork는 앨범 그림 파일의 내용이고 없으면 null이다.
/// HasProgress가 false면 진행 막대와 시간을 감춘다. Artwork는 참조로 비교한다. 곡이 같으면 같은 배열이다.
/// </summary>
public sealed record MediaPanel(
    string Status,
    string? Notice,
    string Title,
    string Artist,
    byte[]? Artwork,
    bool HasProgress,
    double Fraction,
    string Position,
    string Duration,
    bool IsStale);

/// <summary>
/// SCHEDULE 패널. Notice가 있으면 타임라인과 줄 대신 그 글자를 보인다(일정 주소 없음).
/// Blocks와 Now는 타임라인 위의 자리(0~1)다. AllDay는 종일 일정의 줄이고 없으면 null이다.
/// ReceivedAt과 IsDimmed는 오버레이의 일정 줄과 같다.
/// </summary>
public sealed record SchedulePanel(
    string? Notice,
    ViewList<TimeBlock> Blocks,
    double Now,
    string? AllDay,
    ViewList<string> Lines,
    string? ReceivedAt,
    bool IsDimmed);

/// <summary>예보의 한 칸.</summary>
public sealed record ForecastCell(string Time, string Temperature);

/// <summary>
/// WEATHER 패널. Notice가 있으면 그 글자만 보인다(좌표 없음). Attribution은 출처 표기이고 좌표가 없으면 null이다.
/// </summary>
public sealed record WeatherPanel(
    string? Notice,
    string Temperature,
    string Description,
    ViewList<ForecastCell> Hours,
    string? Attribution,
    string? ReceivedAt,
    bool IsDimmed);

/// <summary>ACTIVE WINDOW 패널. 열기 직전에 쓰던 창이다. 없으면 Title이 "—"다.</summary>
public sealed record WindowPanel(string Title, string Process, bool IsStale);

/// <summary>프로세스 한 줄. Fraction은 가장 큰 값에 맞춘 막대의 길이(0~1)다.</summary>
public sealed record ProcessRow(string Name, string Percent, double Fraction);

/// <summary>PROCESSES 패널. 읽지 못했으면 Rows가 "—" 한 줄이다.</summary>
public sealed record ProcessesPanel(ViewList<ProcessRow> Rows, bool IsStale);

/// <summary>단축키 한 줄.</summary>
public sealed record ControlRow(string Key, string Action, bool IsDimmed);

/// <summary>CONTROLS 패널. 설정의 단축키와 Esc.</summary>
public sealed record ControlsPanel(ControlRow Hotkey, ControlRow Escape);

/// <summary>
/// 전체 화면 HUD에 그릴 것 한 벌(06 문서 5절). 창은 이것을 그리기만 한다.
/// 패널마다 값으로 비교되므로 창은 앞의 것과 달라진 패널만 바꾼다.
/// </summary>
public sealed record FullscreenView(
    TitleView Title,
    CoreView Core,
    ClockPanel Clock,
    DiagnosticsPanel Diagnostics,
    NetworkPanel Network,
    ThermalPanel Thermal,
    MediaPanel Media,
    SchedulePanel Schedule,
    WeatherPanel Weather,
    WindowPanel ActiveWindow,
    ProcessesPanel Processes,
    ControlsPanel Controls);

/// <summary>
/// 전체 화면에 그릴 것을 만들 때 저장소 말고 더 알아야 하는 것. Basics는 오버레이와 같은 것이다.
/// Hotkey는 설정의 단축키이고 HotkeyRegistered는 그것을 Windows에 등록했는지다.
/// </summary>
public sealed record FullscreenOptions(OverlayOptions Basics, bool WeatherConfigured, string Hotkey, bool HotkeyRegistered);
