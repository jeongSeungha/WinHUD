using WinHud.Core.Sensors;

namespace WinHud.Experiments.SensorProbe;

/// <summary>시제품이 읽은 센서 하나.</summary>
public sealed record ProbeSensor(string Id, string HardwareType, string Hardware, string Name, SensorKind Kind, float? Value);

/// <summary>실험 2의 통과 판정. CPU 온도와 메인보드 쪽 팬이 둘 다 읽혀야 통과다.</summary>
public sealed record SensorVerdict(bool CpuTemperature, bool MotherboardFan, bool GpuFan)
{
    private static readonly string[] MotherboardSide = { "SuperIO", "EmbeddedController", "Motherboard", "Cooler" };

    public bool Passes => CpuTemperature && MotherboardFan;

    public static SensorVerdict From(IReadOnlyList<ProbeSensor> sensors)
    {
        var cpuTemperature = false;
        var motherboardFan = false;
        var gpuFan = false;
        foreach (var sensor in sensors)
        {
            if (sensor.Kind == SensorKind.Temperature)
            {
                cpuTemperature |= sensor.HardwareType == "Cpu" && sensor.Value is > 0 and < 150;
            }
            else if (sensor.Value is > 0)
            {
                motherboardFan |= Array.IndexOf(MotherboardSide, sensor.HardwareType) >= 0;
                gpuFan |= sensor.HardwareType.StartsWith("Gpu", StringComparison.Ordinal);
            }
        }

        return new SensorVerdict(cpuTemperature, motherboardFan, gpuFan);
    }
}
