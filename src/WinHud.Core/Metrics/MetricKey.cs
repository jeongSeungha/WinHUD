namespace WinHud.Core.Metrics;

/// <summary>항목의 이름. 타입 인자가 그 항목의 값 타입을 정한다.</summary>
public sealed record MetricKey<T>(string Name);
