namespace WinHud.Sources.Windows.Tests;

public class GpuCounterNamesTests
{
    [Fact]
    public void Engine_instance_gives_adapter_and_engine_number()
    {
        var parsed = GpuCounterNames.TryParseEngine(
            "pid_1124_luid_0x00000000_0x0000FB3B_phys_0_eng_3_engtype_VideoDecode", out var luid, out var engine);

        Assert.True(parsed);
        Assert.Equal(0xFB3BL, luid);
        Assert.Equal(3, engine);
    }

    [Fact]
    public void High_part_of_the_adapter_id_is_kept()
    {
        var parsed = GpuCounterNames.TryParseEngine(
            "pid_1_luid_0x00000001_0x00000002_phys_0_eng_0_engtype_3D", out var luid, out var engine);

        Assert.True(parsed);
        Assert.Equal(0x1_0000_0002L, luid);
        Assert.Equal(0, engine);
    }

    [Fact]
    public void Adapter_memory_instance_gives_the_adapter_but_no_engine()
    {
        const string instance = "luid_0x00000000_0x000074A2_phys_0";

        Assert.True(GpuCounterNames.TryParseLuid(instance, out var luid));
        Assert.Equal(0x74A2L, luid);
        Assert.False(GpuCounterNames.TryParseEngine(instance, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("_Total")]
    [InlineData("pid_1_phys_0_eng_0")]
    [InlineData("luid_0xZZ_0x00000001_phys_0")]
    [InlineData("luid_0x00000000")]
    public void Names_without_a_readable_adapter_id_are_rejected(string instance)
    {
        Assert.False(GpuCounterNames.TryParseLuid(instance, out _));
    }
}
