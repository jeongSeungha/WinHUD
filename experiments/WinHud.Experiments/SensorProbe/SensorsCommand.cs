using System.Globalization;
using System.IO;
using System.Security.Principal;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
using WinHud.Core.Sensors;

namespace WinHud.Experiments.SensorProbe;

/// <summary>실험 2: LibreHardwareMonitor로 온도와 팬 속도를 읽어 본다. 관리자 권한으로 돌려야 한다.</summary>
internal static class SensorsCommand
{
    private static readonly TimeSpan SampleGap = TimeSpan.FromSeconds(2);

    public static int Run(string[] args)
    {
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "sensors.txt");
        var samples = Math.Max(1, Options.Int(args, "--samples", 5));

        var report = new ProbeReport("sensors", DateTimeOffset.Now);
        report.Add("elevated", IsElevated() ? "yes" : "no");
        report.Add("pawnIo", PawnIoVersion() ?? "not installed");
        report.Add("library", "LibreHardwareMonitorLib " + typeof(Computer).Assembly.GetName().Version);
        report.Add("samples", samples.ToString(CultureInfo.InvariantCulture));

        var sensors = Read(samples);
        foreach (var sensor in sensors)
        {
            var kind = sensor.Kind == SensorKind.Temperature ? "temperature" : "fan";
            var value = sensor.Value is { } number ? number.ToString("0.0", CultureInfo.InvariantCulture) : "none";
            report.Add("sensor", $"[{sensor.HardwareType}] {sensor.Hardware} | {sensor.Name} | {kind} | {value}");
        }

        AddPipeCheck(report, sensors);

        var verdict = SensorVerdict.From(sensors);
        report.Add("cpuTemperature", verdict.CpuTemperature ? "yes" : "no");
        report.Add("motherboardFan", verdict.MotherboardFan ? "yes" : "no");
        report.Add("gpuFan", verdict.GpuFan ? "yes" : "no");
        report.Add("verdict", verdict.Passes ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());

        return verdict.Passes ? Commands.Ok : Commands.NotMet;
    }

    private static List<ProbeSensor> Read(int samples)
    {
        var computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsGpuEnabled = true };
        var visitor = new UpdateVisitor();
        var latest = new List<ProbeSensor>();

        computer.Open();
        try
        {
            for (var i = 0; i < samples; i++)
            {
                if (i > 0)
                {
                    Thread.Sleep(SampleGap);
                }

                computer.Accept(visitor);
                latest = new List<ProbeSensor>();
                foreach (var hardware in computer.Hardware)
                {
                    Collect(hardware, latest);
                }
            }
        }
        finally
        {
            computer.Close();
        }

        return latest;
    }

    private static void Collect(IHardware hardware, List<ProbeSensor> result)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType is SensorType.Temperature or SensorType.Fan)
            {
                result.Add(new ProbeSensor(
                    sensor.Identifier.ToString(),
                    hardware.HardwareType.ToString(),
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

    /// <summary>읽은 값이 도우미와 HUD 사이의 메시지 형식(계획 1의 SensorMessage)에 실리는지 본다.</summary>
    private static void AddPipeCheck(ProbeReport report, List<ProbeSensor> sensors)
    {
        var samples = new List<SensorSample>();
        foreach (var sensor in sensors)
        {
            if (sensor.Value is { } value && float.IsFinite(value) && samples.Count < SensorMessage.MaxSensors)
            {
                samples.Add(new SensorSample(Clip(sensor.Id), sensor.Kind, Source(sensor.HardwareType), Clip(sensor.Hardware), Clip(sensor.Name), value));
            }
        }

        var line = new SensorMessage(DateTimeOffset.Now, samples).ToLine();
        report.Add("pipeMessageSensors", samples.Count.ToString(CultureInfo.InvariantCulture));
        report.Add("pipeMessageChars", line.Length.ToString(CultureInfo.InvariantCulture));
        report.Add("pipeMessageParses", SensorMessage.TryParse(line, out _) ? "yes" : "no");
    }

    private static string Clip(string text) =>
        text.Length <= SensorMessage.MaxTextLength ? text : text[..SensorMessage.MaxTextLength];

    private static SensorSource Source(string hardwareType) => hardwareType switch
    {
        "Cpu" => SensorSource.Cpu,
        "GpuNvidia" or "GpuAmd" or "GpuIntel" => SensorSource.Gpu,
        "Motherboard" or "SuperIO" or "EmbeddedController" => SensorSource.Board,
        _ => SensorSource.Other,
    };

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static string? PawnIoVersion()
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
