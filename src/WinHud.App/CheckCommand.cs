using System.ComponentModel;
using System.Diagnostics;
using WinHud.Core.Display;
using WinHud.Core.Metrics;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.App;

/// <summary>
/// check 명령(05 문서 9절). HUD를 평소와 같은 경로로 띄워 정해진 시간 동안 돌리고, 그동안 본 것을 결과 파일로 남긴다.
/// </summary>
internal static class CheckCommand
{
    /// <summary>처음 이만큼은 CPU 사용률 계산에서 뺀다. 뜨는 동안의 일은 평소의 사용률이 아니다.</summary>
    public static readonly TimeSpan CpuWarmup = TimeSpan.FromSeconds(5);

    public static ExitCode Run(CheckOptions options, HudHost host, WaitHandle exitRequested)
    {
        var probe = new Probe(host, TimeSpan.FromSeconds(options.Seconds));
        host.Ticked += probe.Look;
        var exit = host.Run(exitRequested);

        var seen = probe.Observation();
        var problems = new List<string>(OverlayChecks.Problems(seen, options.Smoke));
        if (exit != ExitCode.Ok)
        {
            problems.Add("hud: stopped by an error");
        }
        else if (!probe.Finished)
        {
            problems.Add("hud: stopped before the time was up");
        }

        var report = new CheckReport("overlay", DateTimeOffset.Now);
        report.Add("seconds", options.Seconds);
        report.Add("smoke", options.Smoke);
        report.Add("remoteSession", User32.IsRemoteSession);
        report.Add("os", Environment.OSVersion.VersionString);
        report.Add("looks", seen.Looks);
        report.Add("window.visibleLooks", seen.VisibleLooks);
        foreach (var (style, name) in OverlayChecks.Styles)
        {
            report.Add("window." + name, seen.VisibleLooks > 0 && (seen.MissingStyles & style) == 0);
        }

        if (probe.LastWindow is { } window)
        {
            report.Add("window.layout", window.Layout == OverlayLayout.Tall ? "tall" : "compact");
            report.Add("window.margin", window.Margin);
            report.Add("window.scale", window.Scale, "0.00");
            report.Add("window.rect", Text(window.Window));
            report.Add(
                "window.target",
                $"{window.TargetLeft},{window.TargetTop},width {window.TargetWidth}" + (window.TargetHeight is { } height ? $",height {height}" : ""));
            report.Add("window.workArea", Text(window.WorkArea));
        }

        report.Add("window.misplacedLooks", seen.MisplacedLooks);
        report.Add("window.outsideLooks", seen.OutsideLooks);
        report.Add("subscribed", Names(seen.Subscribed));
        report.Add("expected", Names(seen.ExpectedSubscribed));
        report.Add("unexpectedReadings", Names(seen.UnexpectedReadings));
        report.Add("missingValues", Names(seen.MissingValues));
        report.Add("sensors.connected", probe.Last?.SensorsConnected ?? false);

        // 일정은 주소가 있는지와 개수만 적는다. 제목은 화면에만 있다.
        report.Add("agenda.configured", probe.Last?.AgendaConfigured ?? false);
        report.Add(
            "agenda.items",
            host.Store.TryGetLastOk(MetricKeys.Agenda, out var agenda) && agenda.Value is { } items ? items.Count : null,
            "0");

        report.Add("cpu.measuredSeconds", probe.MeasuredSeconds, "0.0");
        report.Add("cpu.appPercent", probe.AppPercent, "0.00");
        report.Add("cpu.helperPercent", probe.HelperPercent, "0.00");
        report.Add("cpu.totalPercent", seen.CpuPercent, "0.00");
        foreach (var problem in problems)
        {
            report.Add("problem", problem);
        }

        report.Add("verdict", problems.Count == 0 ? "PASS" : "FAIL");
        report.Save(options.OutPath);

        if (exit != ExitCode.Ok)
        {
            return exit;
        }

        return problems.Count == 0 ? ExitCode.Ok : ExitCode.CheckNotMet;
    }

    private static string Names(IReadOnlyList<string> names) => names.Count == 0 ? "none" : OverlayChecks.Join(names);

    private static string Text(PixelRect rect) => $"{rect.Left},{rect.Top},{rect.Right},{rect.Bottom}";

    /// <summary>HUD가 1초마다 확인을 끝낼 때 불려서 그때의 HUD를 본다. 화면 스레드에서만 쓴다.</summary>
    private sealed class Probe
    {
        private readonly HudHost _host;
        private readonly TimeSpan _duration;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _looks;
        private int _visibleLooks;
        private long _missingStyles;
        private int _misplacedLooks;
        private int _outsideLooks;
        private CpuMark? _cpuStart;
        private IReadOnlyList<string> _missingValues = Array.Empty<string>();
        private IReadOnlyList<string> _unexpectedReadings = Array.Empty<string>();

        public Probe(HudHost host, TimeSpan duration)
        {
            _host = host;
            _duration = duration;
        }

        /// <summary>정한 시간을 다 채우고 스스로 끝냈는지.</summary>
        public bool Finished { get; private set; }

        public HudLook? Last { get; private set; }

        public WindowLook? LastWindow { get; private set; }

        public double? MeasuredSeconds { get; private set; }

        public double? AppPercent { get; private set; }

        public double? HelperPercent { get; private set; }

        public void Look()
        {
            if (Finished)
            {
                return;
            }

            var hud = _host.Look();
            Last = hud;
            _looks++;
            if (hud.Window is { IsVisible: true } window)
            {
                LastWindow = window;
                _visibleLooks++;
                _missingStyles |= ~window.ExStyle & OverlayChecks.RequiredStyles;
                if (!window.IsAtTarget)
                {
                    _misplacedLooks++;
                }

                if (!OverlayGeometry.IsInside(window.WorkArea, window.Window))
                {
                    _outsideLooks++;
                }
            }

            var elapsed = _clock.Elapsed;
            if (_cpuStart is null && elapsed >= CpuWarmup)
            {
                _cpuStart = Mark(hud);
            }

            if (elapsed >= _duration)
            {
                Finish(hud);
            }
        }

        public OverlayObservation Observation()
        {
            // 일정 수집기는 일정 주소가 있을 때만 있다.
            var expected = HudPipeline.OverlaySources
                .Where(name => name != MetricKeys.Agenda.Name || Last?.AgendaConfigured == true)
                .ToList();

            return new OverlayObservation(
                _looks,
                _visibleLooks,
                _missingStyles,
                _misplacedLooks,
                _outsideLooks,
                Last?.Subscribed ?? Array.Empty<string>(),
                expected,
                _unexpectedReadings,
                _missingValues,
                AppPercent + HelperPercent);
        }

        private void Finish(HudLook hud)
        {
            Finished = true;
            if (_cpuStart is { } start)
            {
                var end = Mark(hud);
                var seconds = (end.Wall - start.Wall).TotalSeconds;
                var all = seconds * Environment.ProcessorCount;
                MeasuredSeconds = seconds;
                AppPercent = (end.App - start.App).TotalSeconds / all * 100.0;

                // 재는 동안 도우미가 바뀌었으면(다시 시작했으면) 도우미의 사용률은 알 수 없다.
                if (start.HelperId is { } id && end.HelperId == id && start.Helper is { } before && end.Helper is { } after)
                {
                    HelperPercent = (after - before).TotalSeconds / all * 100.0;
                }
            }

            var store = _host.Store;
            var missing = new List<string>();
            AddUnlessOk(missing, "cpu", store, MetricKeys.CpuTotal);
            AddUnlessOk(missing, "memory", store, MetricKeys.Memory);
            AddUnlessOk(missing, "gpu", store, MetricKeys.Gpu);
            AddUnlessOk(missing, "network", store, MetricKeys.Network);
            var panel = store.TryGetLatest(MetricKeys.Sensors, out var sensors) && sensors.IsOk ? sensors.Value : null;
            if (panel?.CpuTemperature is null)
            {
                missing.Add("cpu temperature");
            }

            if (panel?.GpuTemperature is null)
            {
                missing.Add("gpu temperature");
            }

            // 전체 화면 HUD에만 있는 항목은 값이 들어와 있으면 안 된다. 보이는 항목만 읽는다(HudPipeline.FullOnlySources).
            var unexpected = new List<string>();
            AddIfRead(unexpected, store, MetricKeys.CpuCores);
            AddIfRead(unexpected, store, MetricKeys.Disks);
            AddIfRead(unexpected, store, MetricKeys.Ping);
            AddIfRead(unexpected, store, MetricKeys.Processes);
            AddIfRead(unexpected, store, MetricKeys.Media);
            AddIfRead(unexpected, store, MetricKeys.Weather);

            _missingValues = missing;
            _unexpectedReadings = unexpected;
            _host.RequestExit();
        }

        private static void AddIfRead<T>(List<string> names, SnapshotStore store, MetricKey<T> key)
        {
            if (store.TryGetLatest(key, out _))
            {
                names.Add(key.Name);
            }
        }

        private static void AddUnlessOk<T>(List<string> missing, string name, SnapshotStore store, MetricKey<T> key)
        {
            if (!store.TryGetLatest(key, out var reading) || !reading.IsOk)
            {
                missing.Add(name);
            }
        }

        private CpuMark Mark(HudLook hud)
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

            return new CpuMark(_clock.Elapsed, self.TotalProcessorTime, helper is null ? null : hud.SensorServerProcessId, helper);
        }

        private sealed record CpuMark(TimeSpan Wall, TimeSpan App, int? HelperId, TimeSpan? Helper);
    }
}
