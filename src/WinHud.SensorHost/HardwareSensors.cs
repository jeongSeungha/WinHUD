using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
using WinHud.Core.Sensors;

namespace WinHud.SensorHost;

/// <summary>
/// LibreHardwareMonitor로 CPU, 메인보드, 그래픽 장치의 온도와 팬 속도를 읽는다. 관리자 권한과 PawnIO가 있어야 다 읽힌다.
/// 라이브러리를 0.9.7 이상으로 올릴 때는 Open 앞에서 PawnIO를 쓰도록 지정해야 한다(설계 5절 "센서 드라이버").
/// </summary>
internal sealed class HardwareSensors : IDisposable
{
    private readonly Computer _computer;
    private readonly UpdateVisitor _visitor = new();

    public HardwareSensors()
    {
        _computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsGpuEnabled = true };
        _computer.Open();
    }

    public static string LibraryVersion =>
        "LibreHardwareMonitorLib " + typeof(Computer).Assembly.GetName().Version;

    /// <summary>설치된 PawnIO의 버전. 없으면 null이다.</summary>
    public static string? PawnIoVersion()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            if (key?.GetValue("DisplayVersion") is string version)
            {
                return version;
            }
        }

        return null;
    }

    /// <summary>모든 장치의 값을 새로 읽어 돌려준다.</summary>
    public IReadOnlyList<SensorSample> Read()
    {
        _computer.Accept(_visitor);

        var raw = new List<RawSensor>();
        foreach (var hardware in _computer.Hardware)
        {
            Collect(hardware, raw);
        }

        return SensorSources.ToSamples(raw);
    }

    public void Dispose() => _computer.Close();

    private static void Collect(IHardware hardware, List<RawSensor> result)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType is SensorType.Temperature or SensorType.Fan)
            {
                result.Add(new RawSensor(
                    sensor.Identifier.ToString(),
                    hardware.HardwareType,
                    hardware.Name,
                    sensor.Name,
                    sensor.SensorType == SensorType.Temperature ? SensorKind.Temperature : SensorKind.Fan,
                    sensor.Value));
            }
        }

        foreach (var child in hardware.SubHardware)
        {
            Collect(child, result);
        }
    }

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);

        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var child in hardware.SubHardware)
            {
                child.Accept(this);
            }
        }

        public void VisitSensor(ISensor sensor)
        {
        }

        public void VisitParameter(IParameter parameter)
        {
        }
    }
}
