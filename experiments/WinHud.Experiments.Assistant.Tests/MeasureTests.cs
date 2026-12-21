using WinHud.Experiments.Assistant.Measure;

namespace WinHud.Experiments.Assistant.Tests;

public class MeasureTests
{
    [Fact]
    public void Only_instances_of_the_process_are_summed()
    {
        var entries = new Dictionary<string, long>
        {
            ["pid_12_luid_0x00000000_0x0000D1A2_phys_0"] = 100,
            ["pid_12_luid_0x00000000_0x0000AAAA_phys_0"] = 5,
            ["pid_123_luid_0x00000000_0x0000D1A2_phys_0"] = 1000,
        };

        Assert.Equal(105, GpuMemory.SumForProcess(entries, 12));
    }

    [Fact]
    public void Cpu_percent_is_spread_over_all_cores()
    {
        Assert.Equal(12.5, ProcessUsage.CpuPercent(cpuMs: 1000, wallMs: 1000, cores: 8));
    }
}
