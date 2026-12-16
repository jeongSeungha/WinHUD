using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Sensors;

public class SensorSelectorTests
{
    private const string Board = "Nuvoton NCT6799D";
    private const string Cpu = "AMD Ryzen 7 7800X3D";
    private const string Card = "NVIDIA GeForce RTX 4070 Ti";
    private const string Integrated = "AMD Radeon(TM) Graphics";

    private static readonly DateTimeOffset Time = new(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(9));

    private static SensorSample Temp(string id, SensorSource source, string device, string name, double value) =>
        new(id, SensorKind.Temperature, source, device, name, value);

    private static SensorSample Fan(string id, SensorSource source, string device, string name, double value) =>
        new(id, SensorKind.Fan, source, device, name, value);

    private static SensorMessage Message(params SensorSample[] sensors) => new(Time, sensors);

    private static SensorSettings Settings(Dictionary<string, string>? labels = null, params string[] hidden) =>
        new(labels ?? new Dictionary<string, string>(), hidden);

    [Fact]
    public void Cpu_temperature_is_the_hottest_cpu_sensor()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Temp("c1", SensorSource.Cpu, Cpu, "CCD1 (Tdie)", 49.6),
            Temp("c2", SensorSource.Cpu, Cpu, "Core (Tctl/Tdie)", 63.1)));

        Assert.Equal(63.1, panel.CpuTemperature);
        Assert.Equal(new SensorRow("c2", SensorKind.Temperature, "CPU", 63.1), Assert.Single(panel.Temperatures));
    }

    [Fact]
    public void Cpu_temperature_ignores_values_that_are_not_temperatures()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Temp("a", SensorSource.Cpu, Cpu, "Core #1 Distance to TjMax", 70),
            Temp("b", SensorSource.Cpu, Cpu, "Core #1", 45),
            Temp("c", SensorSource.Cpu, Cpu, "Core #2", 0),
            Temp("d", SensorSource.Cpu, Cpu, "Core #3", 255)));

        Assert.Equal(45.0, panel.CpuTemperature);
    }

    [Fact]
    public void Gpu_temperature_comes_from_the_device_with_the_most_sensors()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Temp("i0", SensorSource.Gpu, Integrated, "GPU VR SoC", 52),
            Temp("g0", SensorSource.Gpu, Card, "GPU Core", 50),
            Temp("g1", SensorSource.Gpu, Card, "GPU Hot Spot", 60)));

        Assert.Equal(50.0, panel.GpuTemperature);
        Assert.Equal(new SensorRow("g0", SensorKind.Temperature, "GPU", 50), Assert.Single(panel.Temperatures));
    }

    [Fact]
    public void Gpu_temperature_falls_back_to_the_hottest_when_there_is_no_core_sensor()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Temp("g1", SensorSource.Gpu, Card, "GPU Hot Spot", 60),
            Temp("g2", SensorSource.Gpu, Card, "GPU Memory Junction", 66)));

        Assert.Equal(66.0, panel.GpuTemperature);
    }

    [Fact]
    public void A_message_without_sensors_gives_an_empty_panel()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message());

        Assert.Null(panel.CpuTemperature);
        Assert.Null(panel.GpuTemperature);
        Assert.Empty(panel.Temperatures);
        Assert.Empty(panel.Fans);
    }

    [Fact]
    public void Board_temperatures_are_not_shown_by_default()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(Temp("t1", SensorSource.Board, Board, "Temperature #1", 47)));

        Assert.Empty(panel.Temperatures);
    }

    [Fact]
    public void A_labelled_sensor_is_always_shown_with_its_label()
    {
        var selector = new SensorSelector(Settings(new() { ["t1"] = "메인보드", ["f1"] = "CPU 팬" }));

        var panel = selector.Select(Message(
            Temp("t1", SensorSource.Board, Board, "Temperature #1", 47),
            Fan("f1", SensorSource.Board, Board, "Fan #1", 0)));

        Assert.Equal(new SensorRow("t1", SensorKind.Temperature, "메인보드", 47), Assert.Single(panel.Temperatures));
        Assert.Equal(new SensorRow("f1", SensorKind.Fan, "CPU 팬", 0), Assert.Single(panel.Fans));
    }

    [Fact]
    public void A_label_on_the_chosen_cpu_sensor_replaces_the_default_name()
    {
        var selector = new SensorSelector(Settings(new() { ["b"] = "프로세서" }));

        var panel = selector.Select(Message(
            Temp("a", SensorSource.Cpu, Cpu, "Core #1", 40),
            Temp("b", SensorSource.Cpu, Cpu, "Core #2", 45)));

        Assert.Equal(new SensorRow("b", SensorKind.Temperature, "프로세서", 45), Assert.Single(panel.Temperatures));
    }

    [Fact]
    public void A_hidden_sensor_is_left_out_and_the_next_hottest_is_used()
    {
        var selector = new SensorSelector(Settings(null, "b", "f"));

        var panel = selector.Select(Message(
            Temp("a", SensorSource.Cpu, Cpu, "Core #1", 40),
            Temp("b", SensorSource.Cpu, Cpu, "Core #2", 45),
            Fan("f", SensorSource.Board, Board, "Fan #1", 900)));

        Assert.Equal(40.0, panel.CpuTemperature);
        Assert.Empty(panel.Fans);
    }

    [Fact]
    public void Fans_that_never_spun_are_not_shown()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Fan("f1", SensorSource.Board, Board, "Fan #1", 0),
            Fan("f2", SensorSource.Board, Board, "Fan #2", 1279.6)));

        Assert.Equal(new SensorRow("f2", SensorKind.Fan, "Fan #2", 1279.6), Assert.Single(panel.Fans));
    }

    [Fact]
    public void A_fan_that_spun_once_stays_visible_after_it_stops()
    {
        var selector = new SensorSelector(SensorSettings.None);
        selector.Select(Message(Fan("g", SensorSource.Gpu, Card, "GPU Fan 1", 1108)));

        var panel = selector.Select(Message(Fan("g", SensorSource.Gpu, Card, "GPU Fan 1", 0)));

        Assert.Equal(new SensorRow("g", SensorKind.Fan, "GPU Fan 1", 0), Assert.Single(panel.Fans));
    }

    [Fact]
    public void Fans_keep_the_order_of_the_message()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Fan("f2", SensorSource.Board, Board, "Fan #2", 1279.6),
            Fan("g1", SensorSource.Gpu, Card, "GPU Fan 1", 1108),
            Fan("f7", SensorSource.Board, Board, "Fan #7", 874.9)));

        Assert.Equal(new[] { "Fan #2", "GPU Fan 1", "Fan #7" }, panel.Fans.Select(fan => fan.Label));
    }

    /// <summary>계획 2의 실험에서 대상 PC가 내놓은 센서 21개(experiments/results/sensors.txt).</summary>
    [Fact]
    public void The_target_pc_shows_cpu_gpu_and_the_four_fans_that_spin()
    {
        var selector = new SensorSelector(SensorSettings.None);

        var panel = selector.Select(Message(
            Temp("t1", SensorSource.Board, Board, "Temperature #1", 47.0),
            Temp("t2", SensorSource.Board, Board, "Temperature #2", 47.5),
            Temp("t3", SensorSource.Board, Board, "Temperature #3", 25.0),
            Temp("t4", SensorSource.Board, Board, "Temperature #4", 15.0),
            Temp("t5", SensorSource.Board, Board, "Temperature #5", 19.0),
            Temp("t6", SensorSource.Board, Board, "Temperature #6", 20.0),
            Fan("f1", SensorSource.Board, Board, "Fan #1", 0.0),
            Fan("f2", SensorSource.Board, Board, "Fan #2", 1279.6),
            Fan("f3", SensorSource.Board, Board, "Fan #3", 0.0),
            Fan("f4", SensorSource.Board, Board, "Fan #4", 0.0),
            Fan("f5", SensorSource.Board, Board, "Fan #5", 0.0),
            Fan("f6", SensorSource.Board, Board, "Fan #6", 0.0),
            Fan("f7", SensorSource.Board, Board, "Fan #7", 874.9),
            Temp("c1", SensorSource.Cpu, Cpu, "Core (Tctl/Tdie)", 63.1),
            Temp("c2", SensorSource.Cpu, Cpu, "CCD1 (Tdie)", 49.6),
            Temp("i1", SensorSource.Gpu, Integrated, "GPU VR SoC", 52.0),
            Temp("g1", SensorSource.Gpu, Card, "GPU Core", 50.0),
            Fan("g2", SensorSource.Gpu, Card, "GPU Fan 1", 1108.0),
            Fan("g3", SensorSource.Gpu, Card, "GPU Fan 2", 1109.0),
            Temp("g4", SensorSource.Gpu, Card, "GPU Hot Spot", 60.0),
            Temp("g5", SensorSource.Gpu, Card, "GPU Memory Junction", 66.0)));

        Assert.Equal(63.1, panel.CpuTemperature);
        Assert.Equal(50.0, panel.GpuTemperature);
        Assert.Equal(new[] { "CPU", "GPU" }, panel.Temperatures.Select(row => row.Label));
        Assert.Equal(new[] { "Fan #2", "Fan #7", "GPU Fan 1", "GPU Fan 2" }, panel.Fans.Select(row => row.Label));
    }
}
