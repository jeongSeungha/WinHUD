using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricValuesTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    [Fact]
    public void Memory_used_percent_is_used_over_total()
    {
        var memory = new MemoryUsage(32 * GiB, 8 * GiB);

        Assert.Equal(25.0, memory.UsedPercent, 6);
    }

    [Fact]
    public void Memory_used_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new MemoryUsage(0, 0).UsedPercent);
    }

    [Fact]
    public void Gpu_vram_percent_is_used_over_total()
    {
        var gpu = new GpuUsage("Card", 40.0, 3 * GiB, 12 * GiB);

        Assert.Equal(25.0, gpu.VramPercent, 6);
    }

    [Fact]
    public void Gpu_vram_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new GpuUsage("Card", 40.0, 0, 0).VramPercent);
    }

    [Fact]
    public void Disk_used_is_total_minus_free()
    {
        var disk = new DiskUsage("C:", 1000, 250);

        Assert.Equal(750, disk.UsedBytes);
        Assert.Equal(75.0, disk.UsedPercent, 6);
    }

    [Fact]
    public void Disk_used_percent_is_zero_when_total_is_unknown()
    {
        Assert.Equal(0.0, new DiskUsage("C:", 0, 0).UsedPercent);
    }

    [Fact]
    public void Disconnected_network_has_no_address_and_no_speed()
    {
        var network = NetworkState.Disconnected;

        Assert.False(network.IsConnected);
        Assert.Equal("", network.InterfaceName);
        Assert.Equal("", network.Address);
        Assert.Equal(0.0, network.DownBytesPerSecond);
        Assert.Equal(0.0, network.UpBytesPerSecond);
    }

    [Fact]
    public void No_active_window_and_no_media_are_empty()
    {
        Assert.Equal(new ActiveWindow("", ""), ActiveWindow.None);
        Assert.Equal(new MediaInfo("", "", false), MediaInfo.None);
    }
}
