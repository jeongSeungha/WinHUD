using WinHud.Core.Settings;

namespace WinHud.Core.Sensors;

/// <summary>
/// 도우미가 보낸 센서 가운데 화면에 보여줄 것을 고르고 이름을 붙인다(설계 5절 "보여줄 센서").
/// 한 번이라도 돈 팬을 기억하므로 HUD가 도는 동안 하나를 계속 쓴다.
/// </summary>
public sealed class SensorSelector
{
    public const string CpuLabel = "CPU";
    public const string GpuLabel = "GPU";

    private const string GpuCoreName = "GPU Core";
    private const string DistanceMarker = "Distance to TjMax";

    // 기억하는 팬 id의 수에 한도를 둔다. 메시지는 믿지 않는 입력이라 id가 끝없이 바뀔 수 있다.
    private const int MaxRememberedFans = 1024;

    private readonly SensorSettings _settings;
    private readonly HashSet<string> _hidden;
    private readonly HashSet<string> _spun = new(StringComparer.Ordinal);

    public SensorSelector(SensorSettings settings)
    {
        _settings = settings;
        _hidden = new HashSet<string>(settings.Hidden, StringComparer.Ordinal);
    }

    public SensorPanel Select(SensorMessage message)
    {
        var visible = message.Sensors.Where(sensor => !_hidden.Contains(sensor.Id)).ToList();
        var cpu = PickCpu(visible);
        var gpu = PickGpu(visible);

        var temperatures = new List<SensorRow>();
        if (cpu is not null)
        {
            temperatures.Add(Row(cpu, CpuLabel));
        }

        if (gpu is not null)
        {
            temperatures.Add(Row(gpu, GpuLabel));
        }

        var fans = new List<SensorRow>();
        foreach (var sensor in visible)
        {
            var labelled = _settings.Labels.ContainsKey(sensor.Id);
            if (sensor.Kind == SensorKind.Temperature)
            {
                if (labelled && sensor.Id != cpu?.Id && sensor.Id != gpu?.Id)
                {
                    temperatures.Add(Row(sensor, sensor.Name));
                }

                continue;
            }

            if (sensor.Value > 0 && _spun.Count < MaxRememberedFans)
            {
                _spun.Add(sensor.Id);
            }

            if (labelled || _spun.Contains(sensor.Id))
            {
                fans.Add(Row(sensor, sensor.Name));
            }
        }

        return new SensorPanel(cpu?.Value, gpu?.Value, temperatures, fans);
    }

    private static SensorSample? PickCpu(List<SensorSample> sensors) =>
        sensors
            .Where(sensor => sensor.Source == SensorSource.Cpu
                && IsTemperature(sensor)
                && !sensor.Name.Contains(DistanceMarker, StringComparison.OrdinalIgnoreCase))
            .MaxBy(sensor => sensor.Value);

    private static SensorSample? PickGpu(List<SensorSample> sensors)
    {
        var gpus = sensors.Where(sensor => sensor.Source == SensorSource.Gpu).ToList();

        // 센서가 가장 많은 장치. 수가 같으면 먼저 나온 장치다.
        var device = gpus.GroupBy(sensor => sensor.Device, StringComparer.Ordinal).MaxBy(group => group.Count())?.Key;
        if (device is null)
        {
            return null;
        }

        var temperatures = gpus.Where(sensor => sensor.Device == device && IsTemperature(sensor)).ToList();
        return temperatures.FirstOrDefault(sensor => sensor.Name == GpuCoreName)
            ?? temperatures.MaxBy(sensor => sensor.Value);
    }

    // 0 이하이거나 150 이상인 값은 온도 센서가 내는 값이 아니다.
    private static bool IsTemperature(SensorSample sensor) =>
        sensor.Kind == SensorKind.Temperature && sensor.Value > 0 && sensor.Value < 150;

    private SensorRow Row(SensorSample sensor, string fallback) =>
        new(sensor.Id, sensor.Kind, _settings.Labels.TryGetValue(sensor.Id, out var label) ? label : fallback, sensor.Value);
}
