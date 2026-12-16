namespace WinHud.Sources.Windows.Tests;

public class GpuLoadTests
{
    private const long CardA = 0x0000FB3B;
    private const long CardB = 0x000074A2;
    private const long GiB = 1024L * 1024 * 1024;

    private static string Adapter(long luid) => $"luid_0x{luid >> 32:X8}_0x{luid & 0xFFFFFFFF:X8}_phys_0";

    private static string Engine(int pid, long luid, int engine, string type = "3D") =>
        $"pid_{pid}_{Adapter(luid)}_eng_{engine}_engtype_{type}";

    [Fact]
    public void Usage_is_the_busiest_engine_after_adding_up_processes()
    {
        var rates = new Dictionary<string, double>
        {
            [Engine(100, CardA, 0)] = 30.0,
            [Engine(200, CardA, 0)] = 25.0,
            [Engine(100, CardA, 1, "VideoDecode")] = 40.0,
            [Engine(300, CardB, 0)] = 90.0,
        };

        Assert.Equal(55.0, GpuLoad.Busiest(rates, CardA), 6);
    }

    [Fact]
    public void Usage_is_capped_at_one_hundred()
    {
        var rates = new Dictionary<string, double>
        {
            [Engine(100, CardA, 0)] = 70.0,
            [Engine(200, CardA, 0)] = 60.0,
        };

        Assert.Equal(100.0, GpuLoad.Busiest(rates, CardA));
    }

    [Fact]
    public void Usage_is_zero_without_engines_for_the_adapter()
    {
        var rates = new Dictionary<string, double> { [Engine(300, CardB, 0)] = 90.0 };

        Assert.Equal(0.0, GpuLoad.Busiest(rates, CardA));
        Assert.False(GpuLoad.HasEngines(rates.Keys, CardA));
    }

    [Fact]
    public void Has_engines_is_true_when_the_adapter_appears()
    {
        var instances = new[] { Engine(300, CardB, 0), Engine(100, CardA, 2) };

        Assert.True(GpuLoad.HasEngines(instances, CardA));
    }

    [Fact]
    public void Dedicated_memory_adds_up_the_instances_of_the_adapter()
    {
        var rawValues = new Dictionary<string, long>
        {
            [Adapter(CardA)] = 3 * GiB,
            [Adapter(CardB)] = 1 * GiB,
            ["_Total"] = 4 * GiB,
        };

        Assert.Equal((ulong)(3 * GiB), GpuLoad.DedicatedBytes(rawValues, CardA));
    }
}
