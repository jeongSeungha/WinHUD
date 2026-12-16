using LibreHardwareMonitor.Hardware;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost;

/// <summary>라이브러리에서 읽은 센서 하나. 아직 다듬지 않은 값이다.</summary>
internal sealed record RawSensor(string Id, HardwareType HardwareType, string Device, string Name, SensorKind Kind, float? Value);

/// <summary>라이브러리에서 읽은 센서를 HUD로 보낼 모양으로 바꾼다. 무엇을 보여줄지는 여기서 고르지 않는다.</summary>
internal static class SensorSources
{
    public static SensorSource From(HardwareType type) => type switch
    {
        HardwareType.Cpu => SensorSource.Cpu,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => SensorSource.Gpu,
        HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController => SensorSource.Board,
        _ => SensorSource.Other,
    };

    /// <summary>메시지의 한도(센서 수, 글자 수)에 맞춘다. 이 결과로 만든 메시지는 항상 HUD의 검사를 통과한다.</summary>
    public static IReadOnlyList<SensorSample> ToSamples(IEnumerable<RawSensor> sensors)
    {
        var samples = new List<SensorSample>();
        foreach (var sensor in sensors)
        {
            if (samples.Count == SensorMessage.MaxSensors)
            {
                break;
            }

            if (sensor.Value is not { } value || !float.IsFinite(value))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(sensor.Id) || string.IsNullOrWhiteSpace(sensor.Device) || string.IsNullOrWhiteSpace(sensor.Name))
            {
                continue;
            }

            samples.Add(new SensorSample(
                Clip(sensor.Id),
                sensor.Kind,
                From(sensor.HardwareType),
                Clip(sensor.Device),
                Clip(sensor.Name),
                Math.Round((double)value, 1)));
        }

        return samples;
    }

    private static string Clip(string text) =>
        text.Length <= SensorMessage.MaxTextLength ? text : text[..SensorMessage.MaxTextLength];
}
