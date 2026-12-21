using WinHud.Experiments.Assistant.Local;

namespace WinHud.Experiments.Assistant.Tests;

public class NativeSetupTests
{
    [Fact]
    public void The_offload_line_is_read_from_the_native_log()
    {
        Assert.Equal("49/49", NativeSetup.ParseOffload("load_tensors: offloaded 49/49 layers to GPU\n"));
        Assert.Null(NativeSetup.ParseOffload("load_tensors: CPU_Mapped model buffer size = 600.00 MiB"));
    }
}
