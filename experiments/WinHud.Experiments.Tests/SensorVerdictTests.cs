using WinHud.Core.Sensors;
using WinHud.Experiments.SensorProbe;

namespace WinHud.Experiments.Tests;

public class SensorVerdictTests
{
    private static ProbeSensor Temperature(string hardwareType, float? value) =>
        new("/id", hardwareType, "Hardware", "Temperature", SensorKind.Temperature, value);

    private static ProbeSensor Fan(string hardwareType, float? value) =>
        new("/id", hardwareType, "Hardware", "Fan", SensorKind.Fan, value);

    [Fact]
    public void Cpu_temperature_and_a_motherboard_fan_pass()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("SuperIO", 920f) });

        Assert.True(verdict.CpuTemperature);
        Assert.True(verdict.MotherboardFan);
        Assert.False(verdict.GpuFan);
        Assert.True(verdict.Passes);
    }

    [Fact]
    public void Without_a_fan_the_verdict_fails()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f) });

        Assert.True(verdict.CpuTemperature);
        Assert.False(verdict.MotherboardFan);
        Assert.False(verdict.Passes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    [InlineData(200f)]
    public void Implausible_cpu_temperature_is_not_counted(float? value)
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", value), Fan("SuperIO", 920f) });

        Assert.False(verdict.CpuTemperature);
        Assert.False(verdict.Passes);
    }

    [Fact]
    public void Temperature_on_other_hardware_is_not_a_cpu_temperature()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("GpuNvidia", 60f), Fan("SuperIO", 920f) });

        Assert.False(verdict.CpuTemperature);
    }

    [Fact]
    public void Gpu_fan_alone_is_reported_but_does_not_pass()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("GpuNvidia", 1200f) });

        Assert.True(verdict.GpuFan);
        Assert.False(verdict.MotherboardFan);
        Assert.False(verdict.Passes);
    }

    [Fact]
    public void Stopped_fan_is_not_counted()
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Temperature("Cpu", 48f), Fan("SuperIO", 0f) });

        Assert.False(verdict.MotherboardFan);
    }

    [Theory]
    [InlineData("SuperIO")]
    [InlineData("EmbeddedController")]
    [InlineData("Motherboard")]
    [InlineData("Cooler")]
    public void Fans_on_motherboard_side_hardware_count(string hardwareType)
    {
        var verdict = SensorVerdict.From(new List<ProbeSensor> { Fan(hardwareType, 800f) });

        Assert.True(verdict.MotherboardFan);
    }
}
