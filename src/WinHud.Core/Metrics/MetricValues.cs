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

/// <summary>재생 중이거나 멈춰 둔 미디어.</summary>
public sealed record MediaInfo(string Title, string Artist, bool IsPlaying)
{
    public static MediaInfo None { get; } = new("", "", false);
}
