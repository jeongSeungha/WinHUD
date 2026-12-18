using WinHud.Core.Online;
using WinHud.Core.Sensors;

namespace WinHud.Core.Metrics;

/// <summary>항목 이름. 수집기는 이 이름으로 값을 넣고 화면은 이 이름으로 값을 읽는다.</summary>
public static class MetricKeys
{
    /// <summary>CPU 전체 사용률(%).</summary>
    public static readonly MetricKey<double> CpuTotal = new("cpu.total");

    /// <summary>논리 프로세서별 사용률(%). 번호 순이다.</summary>
    public static readonly MetricKey<IReadOnlyList<double>> CpuCores = new("cpu.cores");

    public static readonly MetricKey<MemoryUsage> Memory = new("memory");

    public static readonly MetricKey<GpuUsage> Gpu = new("gpu");

    public static readonly MetricKey<IReadOnlyList<DiskUsage>> Disks = new("disks");

    public static readonly MetricKey<NetworkState> Network = new("network");

    /// <summary>핑 응답 시간(ms).</summary>
    public static readonly MetricKey<double> Ping = new("ping");

    /// <summary>CPU를 많이 쓰는 순으로 최대 5개.</summary>
    public static readonly MetricKey<IReadOnlyList<ProcessUsage>> Processes = new("processes");

    public static readonly MetricKey<ActiveWindow> ActiveWindow = new("activeWindow");

    public static readonly MetricKey<MediaInfo> Media = new("media");

    /// <summary>화면에 보여줄 온도와 팬. 센서 도우미에서 받는다.</summary>
    public static readonly MetricKey<SensorPanel> Sensors = new("sensors");

    /// <summary>오늘 일정. 종일 일정이 먼저, 그다음 시작 시각 순이다. 일정 주소에서 받는다.</summary>
    public static readonly MetricKey<IReadOnlyList<AgendaItem>> Agenda = new("agenda");

    /// <summary>현재 날씨와 6시간 예보. 설정에 좌표가 있을 때만 받는다.</summary>
    public static readonly MetricKey<WeatherReport> Weather = new("weather");
}
