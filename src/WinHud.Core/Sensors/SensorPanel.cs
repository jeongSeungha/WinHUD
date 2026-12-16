namespace WinHud.Core.Sensors;

/// <summary>화면의 한 줄. 이름과 값이다.</summary>
public sealed record SensorRow(string Id, SensorKind Kind, string Label, double Value);

/// <summary>
/// 화면에 보여줄 온도와 팬. CpuTemperature와 GpuTemperature는 오버레이의 게이지 옆에 쓰고
/// Temperatures와 Fans는 전체 화면의 목록에 쓴다. 고를 센서가 없으면 null이다.
/// </summary>
public sealed record SensorPanel(
    double? CpuTemperature,
    double? GpuTemperature,
    IReadOnlyList<SensorRow> Temperatures,
    IReadOnlyList<SensorRow> Fans);
