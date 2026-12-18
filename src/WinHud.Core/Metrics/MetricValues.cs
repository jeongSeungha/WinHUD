namespace WinHud.Core.Metrics;

/// <summary>물리 메모리. 단위는 바이트.</summary>
public sealed record MemoryUsage(ulong TotalBytes, ulong UsedBytes)
{
    public double UsedPercent => TotalBytes == 0 ? 0 : 100.0 * UsedBytes / TotalBytes;
}

/// <summary>그래픽카드 하나의 사용률과 전용 메모리(VRAM). 메모리 단위는 바이트.</summary>
public sealed record GpuUsage(string Name, double UsagePercent, ulong VramUsedBytes, ulong VramTotalBytes)
{
    public double VramPercent => VramTotalBytes == 0 ? 0 : 100.0 * VramUsedBytes / VramTotalBytes;
}

/// <summary>드라이브 하나. 단위는 바이트.</summary>
public sealed record DiskUsage(string Name, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;

    public double UsedPercent => TotalBytes <= 0 ? 0 : 100.0 * UsedBytes / TotalBytes;
}

/// <summary>인터넷으로 나가는 네트워크 연결의 상태와 속도. 속도 단위는 초당 바이트.</summary>
public sealed record NetworkState(bool IsConnected, string InterfaceName, string Address, double DownBytesPerSecond, double UpBytesPerSecond)
{
    public static NetworkState Disconnected { get; } = new(false, "", "", 0, 0);
}

/// <summary>프로세스 하나의 CPU 사용률. 모든 코어를 합친 전체를 100으로 본다.</summary>
public sealed record ProcessUsage(int Id, string Name, double CpuPercent);

/// <summary>사용자가 쓰고 있는 창.</summary>
public sealed record ActiveWindow(string Title, string ProcessName)
{
    public static ActiveWindow None { get; } = new("", "");
}

/// <summary>
/// 미디어의 재생 위치(06 문서 4절). Position과 Duration은 곡의 처음부터 잰 것이다.
/// UpdatedAt은 재생하는 프로그램이 이 위치를 알려 준 시각이고, Rate는 재생 속도(보통 1)다.
/// </summary>
public sealed record MediaTimeline(TimeSpan Position, TimeSpan Duration, DateTimeOffset UpdatedAt, double Rate);

/// <summary>
/// 재생 중이거나 멈춰 둔 미디어. Timeline은 프로그램이 전체 길이를 알려 주지 않으면 null이다.
/// Artwork는 앨범 그림 파일의 내용이고 없으면 null이다. 곡이 같은 동안에는 같은 배열이라, 값이 같은지는 배열의 참조로 본다.
/// </summary>
public sealed record MediaInfo(string Title, string Artist, bool IsPlaying, MediaTimeline? Timeline = null, byte[]? Artwork = null)
{
    public static MediaInfo None { get; } = new("", "", false);
}
