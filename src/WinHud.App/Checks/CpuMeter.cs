using System.ComponentModel;
using System.Diagnostics;
using WinHud.Sources.Windows;

namespace WinHud.App.Checks;

/// <summary>
/// check 명령이 재는 CPU 사용률. 앱과 센서 도우미의 CPU 시간을 두 번 읽어 그 사이의 평균을 낸다.
/// 모든 논리 프로세서를 다 쓰면 100%다.
/// </summary>
internal sealed class CpuMeter
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Mark? _start;

    public bool IsStarted => _start is not null;

    public double? MeasuredSeconds { get; private set; }

    public double? AppPercent { get; private set; }

    public double? HelperPercent { get; private set; }

    /// <summary>앱과 도우미를 합친 것. 둘 가운데 하나라도 모르면 null이다.</summary>
    public double? TotalPercent => AppPercent + HelperPercent;

    /// <summary>재기 시작한다.</summary>
    public void Start(HudLook hud) => _start = Read(hud);

    /// <summary>재기를 끝낸다. 시작하지 않았으면 아무것도 남기지 않는다.</summary>
    public void Stop(HudLook hud)
    {
        if (_start is not { } start)
        {
            return;
        }

        var end = Read(hud);
        var seconds = (end.Wall - start.Wall).TotalSeconds;
        if (seconds <= 0)
        {
            return;
        }

        var all = seconds * Environment.ProcessorCount;
        MeasuredSeconds = seconds;
        AppPercent = (end.App - start.App).TotalSeconds / all * 100.0;

        // 재는 동안 도우미가 바뀌었으면(다시 시작했으면) 도우미의 사용률은 알 수 없다.
        if (start.HelperId is { } id && end.HelperId == id && start.Helper is { } before && end.Helper is { } after)
        {
            HelperPercent = (after - before).TotalSeconds / all * 100.0;
        }
    }

    private Mark Read(HudLook hud)
    {
        using var self = Process.GetCurrentProcess();
        TimeSpan? helper = null;
        if (hud.SensorsConnected && hud.SensorServerProcessId is { } id)
        {
            try
            {
                helper = PipeServerProcess.CpuTime(id);
            }
            catch (Win32Exception)
            {
                // 도우미가 이미 끝났다.
            }
        }

        return new Mark(_clock.Elapsed, self.TotalProcessorTime, helper is null ? null : hud.SensorServerProcessId, helper);
    }

    private sealed record Mark(TimeSpan Wall, TimeSpan App, int? HelperId, TimeSpan? Helper);
}
