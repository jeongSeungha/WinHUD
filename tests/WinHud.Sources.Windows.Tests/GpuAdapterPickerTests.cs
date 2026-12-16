namespace WinHud.Sources.Windows.Tests;

public class GpuAdapterPickerTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;

    [Fact]
    public void Discrete_card_wins_over_integrated_graphics()
    {
        var adapters = new[]
        {
            new GpuAdapter("AMD Radeon(TM) Graphics", 1, GiB / 2, false),
            new GpuAdapter("NVIDIA GeForce RTX 4070 Ti", 2, 12 * GiB, false),
            new GpuAdapter("Microsoft Basic Render Driver", 3, 0, true),
        };

        Assert.Equal("NVIDIA GeForce RTX 4070 Ti", GpuAdapterPicker.Pick(adapters)?.Name);
    }

    [Fact]
    public void Software_adapters_are_ignored()
    {
        var adapters = new[] { new GpuAdapter("Microsoft Basic Render Driver", 3, 16 * GiB, true) };

        Assert.Null(GpuAdapterPicker.Pick(adapters));
    }

    [Fact]
    public void First_adapter_wins_a_tie()
    {
        var adapters = new[]
        {
            new GpuAdapter("First", 1, 8 * GiB, false),
            new GpuAdapter("Second", 2, 8 * GiB, false),
        };

        Assert.Equal("First", GpuAdapterPicker.Pick(adapters)?.Name);
    }
}
