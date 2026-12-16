using LibreHardwareMonitor.Hardware;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost.Tests;

public class SensorSourcesTests
{
    private static RawSensor Fan(string id = "/lpc/x/0/fan/1", string device = "Board", string name = "Fan #2", float? value = 1000f) =>
        new(id, HardwareType.SuperIO, device, name, SensorKind.Fan, value);

    [Theory]
    [InlineData(HardwareType.Cpu, SensorSource.Cpu)]
    [InlineData(HardwareType.GpuNvidia, SensorSource.Gpu)]
    [InlineData(HardwareType.GpuAmd, SensorSource.Gpu)]
    [InlineData(HardwareType.GpuIntel, SensorSource.Gpu)]
    [InlineData(HardwareType.Motherboard, SensorSource.Board)]
    [InlineData(HardwareType.SuperIO, SensorSource.Board)]
    [InlineData(HardwareType.EmbeddedController, SensorSource.Board)]
    [InlineData(HardwareType.Storage, SensorSource.Other)]
    [InlineData(HardwareType.Memory, SensorSource.Other)]
    public void Hardware_type_maps_to_a_source(HardwareType type, SensorSource expected)
    {
        Assert.Equal(expected, SensorSources.From(type));
    }

    [Fact]
    public void A_sample_keeps_the_id_device_and_name()
    {
        var raw = new RawSensor(
            "/amdcpu/0/temperature/2", HardwareType.Cpu, "AMD Ryzen 7 7800X3D", "Core (Tctl/Tdie)", SensorKind.Temperature, 63.125f);

        var sample = Assert.Single(SensorSources.ToSamples(new[] { raw }));

        Assert.Equal(
            new SensorSample("/amdcpu/0/temperature/2", SensorKind.Temperature, SensorSource.Cpu, "AMD Ryzen 7 7800X3D", "Core (Tctl/Tdie)", 63.1),
            sample);
    }

    [Fact]
    public void Values_are_rounded_to_one_decimal()
    {
        var sample = Assert.Single(SensorSources.ToSamples(new[] { Fan(value: 1279.56f) }));

        Assert.Equal(1279.6, sample.Value);
    }

    [Fact]
    public void Sensors_without_a_finite_value_are_left_out()
    {
        var samples = SensorSources.ToSamples(new[]
        {
            Fan(id: "a", value: null),
            Fan(id: "b", value: float.NaN),
            Fan(id: "c", value: float.PositiveInfinity),
            Fan(id: "d", value: 0f),
        });

        Assert.Equal("d", Assert.Single(samples).Id);
    }

    [Fact]
    public void Sensors_with_blank_text_are_left_out()
    {
        var samples = SensorSources.ToSamples(new[]
        {
            Fan(id: ""),
            Fan(id: "b", device: " "),
            Fan(id: "c", name: ""),
            Fan(id: "d"),
        });

        Assert.Equal("d", Assert.Single(samples).Id);
    }

    [Fact]
    public void Long_text_is_clipped_to_the_message_limit()
    {
        var text = new string('x', 200);

        var sample = Assert.Single(SensorSources.ToSamples(new[] { Fan(id: text, device: text, name: text) }));

        Assert.Equal(SensorMessage.MaxTextLength, sample.Id.Length);
        Assert.Equal(SensorMessage.MaxTextLength, sample.Device.Length);
        Assert.Equal(SensorMessage.MaxTextLength, sample.Name.Length);
    }

    [Fact]
    public void No_more_sensors_than_the_message_limit_are_kept()
    {
        var raw = Enumerable.Range(0, 200).Select(i => Fan(id: $"f{i}"));

        Assert.Equal(SensorMessage.MaxSensors, SensorSources.ToSamples(raw).Count);
    }

    [Fact]
    public void Whatever_the_hardware_reports_the_message_is_valid()
    {
        var text = new string('팬', 200);
        var raw = Enumerable.Range(0, 200).Select(i => Fan(id: text + i, device: text, name: text, value: i * 1.05f));

        var line = new SensorMessage(DateTimeOffset.Now, SensorSources.ToSamples(raw)).ToLine();

        Assert.True(SensorMessage.TryParse(line, out _));
    }
}
