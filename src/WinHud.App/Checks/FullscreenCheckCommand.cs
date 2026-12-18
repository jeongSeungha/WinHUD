using System.Diagnostics;
using WinHud.App.Pipeline;
using WinHud.App.Shell;
using WinHud.Core.Display;
using WinHud.Core.Metrics;

namespace WinHud.App.Checks;

/// <summary>
/// check --fullscreen 명령(06 문서 8절). HUD를 평소와 같은 경로로 띄우고, 전체 화면을 연 채로 정해진 시간 동안 돌린 뒤,
/// 닫고, 그동안 본 것을 결과 파일로 남긴다. 단축키를 누르는 대신 같은 여는 경로를 부른다.
/// </summary>
internal static class FullscreenCheckCommand
{
    /// <summary>
    /// HUD가 수집을 시작하기를 기다리는 한도. 다른 앱이 전체 화면이면 오버레이가 쉬어서 시작하지 않으므로, 지나면 그대로 연다.
    /// </summary>
    public static readonly TimeSpan StartLimit = TimeSpan.FromSeconds(10);

    /// <summary>열어 달라고 한 뒤 열린 것이 보일 때까지 기다리는 한도.</summary>
    public static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(3);

    public static ExitCode Run(CheckOptions options, HudHost host, WaitHandle exitRequested)
    {
        var probe = new Probe(host, TimeSpan.FromSeconds(options.Seconds));
        host.Ticked += probe.Look;
        var exit = host.Run(exitRequested);

        var seen = probe.Observation();
        var problems = new List<string>(FullscreenChecks.Problems(seen, options.Smoke));
        if (exit != ExitCode.Ok)
        {
            problems.Add("hud: stopped by an error");
        }
        else if (!probe.Finished)
        {
            problems.Add("hud: stopped before the time was up");
        }

        var report = new CheckReport("fullscreen", DateTimeOffset.Now);
        report.Add("seconds", options.Seconds);
        report.Add("smoke", options.Smoke);
        report.Add("remoteSession", User32.IsRemoteSession);
        report.Add("os", Environment.OSVersion.VersionString);
        report.Add("opened", seen.Opened);
        report.Add("closedEarly", seen.ClosedEarly);
        report.Add("looks", seen.OpenLooks);
        if (probe.LastWindow is { } window)
        {
            report.Add("window.rect", Text(window.Window));
            report.Add("window.monitor", Text(window.Monitor));
        }

        report.Add("window.misplacedLooks", seen.MisplacedLooks);
        report.Add("window.topmost", seen.OpenLooks > 0 && seen.NotTopmostLooks == 0);
        report.Add("window.foreground", seen.BecameForeground);
        report.Add("overlay.shownLooks", seen.OverlayShownLooks);
        report.Add("overlay.backSeconds", seen.OverlayBackSeconds, "0.0");
        report.Add("subscribed", Names(seen.Subscribed));
        report.Add("expected", Names(seen.ExpectedSubscribed));
        report.Add("sources.wrongLooks", seen.WrongSourceLooks);
        report.Add("sources.backSeconds", seen.SourcesBackSeconds, "0.0");
        report.Add("missingValues", Names(seen.MissingValues));
        report.Add("sensors.connected", probe.SensorsConnected);
        report.Add("sensors.fans", probe.Fans);

        // 날씨는 좌표가 있는지만, 미디어는 재생 정보가 있는지만 적는다. 좌표, 제목, 가수는 화면에만 있다.
        report.Add("weather.configured", probe.WeatherConfigured);
        report.Add("media.present", probe.MediaPresent);
        report.Add("hotkey.registered", seen.HotkeyRegistered);

        var frames = seen.Frames;
        if (probe.MaxFps is { } cap)
        {
            report.Add("frames.maxFps", cap);
        }
        else
        {
            report.Add("frames.maxFps", "none");
        }

        report.Add("frames.targetFps", frames.TargetFps);
        report.Add("frames.count", frames.Frames);
        report.Add("frames.seconds", frames.Seconds, "0.0");
        report.Add("frames.averageFps", frames.AverageFps, "0.0");
        report.Add("frames.maxIntervalMs", frames.MaxIntervalMs, "0.0");
        report.Add("frames.slowPercent", frames.SlowFramePercent, "0.00");

        // CPU 사용률은 적기만 한다. 전체 화면에는 CPU 사용률 목표가 없다.
        report.Add("cpu.measuredSeconds", probe.Cpu.MeasuredSeconds, "0.0");
        report.Add("cpu.appPercent", probe.Cpu.AppPercent, "0.00");
        report.Add("cpu.helperPercent", probe.Cpu.HelperPercent, "0.00");
        report.Add("cpu.totalPercent", probe.Cpu.TotalPercent, "0.00");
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

    /// <summary>
    /// HUD가 확인을 끝낼 때마다(1초마다, 그리고 열고 닫을 때) 불려서 그때의 HUD를 본다. 화면 스레드에서만 쓴다.
    /// 순서: 수집이 시작되기를 기다린다 → 연다 → 정한 시간 동안 본다 → 닫는다 → 되돌아오는지 본다 → HUD를 끝낸다.
    /// </summary>
    private sealed class Probe
    {
        private readonly HudHost _host;
        private readonly TimeSpan _duration;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private Step _step = Step.Starting;
        private TimeSpan _requestedAt;
        private TimeSpan _openedAt;
        private TimeSpan _closedAt;
        private bool _opened;
        private bool _closedEarly;
        private int _openLooks;
        private int _misplacedLooks;
        private int _notTopmostLooks;
        private bool _becameForeground;
        private int _overlayShownLooks;
        private int _wrongSourceLooks;
        private IReadOnlyList<string> _subscribed = Array.Empty<string>();
        private IReadOnlyList<string>? _wrongSubscribed;
        private IReadOnlyList<string> _expected = Array.Empty<string>();
        private double? _overlayBack;
        private double? _sourcesBack;
        private IReadOnlyList<string> _missingValues = Array.Empty<string>();
        private FrameSummary? _frames;
        private bool _hotkeyRegistered;

        public Probe(HudHost host, TimeSpan duration)
        {
            _host = host;
            _duration = duration;
        }

        private enum Step
        {
            Starting,
            Opening,
            Open,
            Closing,
            Done,
        }

        /// <summary>끝까지 보고 스스로 끝냈는지.</summary>
        public bool Finished { get; private set; }

        public FullscreenWindowLook? LastWindow { get; private set; }

        public CpuMeter Cpu { get; } = new();

        public bool SensorsConnected { get; private set; }

        public int Fans { get; private set; }

        public bool WeatherConfigured { get; private set; }

        public bool MediaPresent { get; private set; }

        /// <summary>프레임 상한. null이면 상한이 없다.</summary>
        public int? MaxFps { get; private set; }

        public void Look()
        {
            if (_step == Step.Done)
            {
                return;
            }

            var now = _clock.Elapsed;
            var hud = _host.Look();
            var full = _host.LookFullscreen();
            MaxFps = full.MaxFps;
            WeatherConfigured = full.WeatherConfigured;
            switch (_step)
            {
                case Step.Starting:
                    if (hud.Subscribed.Count > 0 || now >= StartLimit)
                    {
                        _step = Step.Opening;
                        _requestedAt = now;
                        _host.RequestFullscreen(true);
                    }

                    break;

                case Step.Opening:
                    if (full.IsOpen)
                    {
                        _opened = true;
                        _openedAt = now;
                        _step = Step.Open;
                        LookOpen(now, hud, full);
                    }
                    else if (now - _requestedAt >= OpenLimit)
                    {
                        // 여는 경로를 불렀는데 열리지 않았다.
                        Finish();
                    }

                    break;

                case Step.Open:
                    LookOpen(now, hud, full);
                    break;

                case Step.Closing:
                    LookClosed(now, hud, full);
                    break;
            }
        }

        public FullscreenObservation Observation() => new(
            _opened,
            _closedEarly,
            _openLooks,
            _misplacedLooks,
            _notTopmostLooks,
            _becameForeground,
            _overlayShownLooks,
            _wrongSourceLooks,
            _wrongSubscribed ?? _subscribed,
            _expected,
            _overlayBack,
            _sourcesBack,
            _missingValues,
            _frames ?? new FrameSummary(FrameStats.TargetFor(MaxFps), 0, 0, 0, 0, 0),
            _hotkeyRegistered);

        // 열려 있는 동안: 창, 오버레이, 읽는 항목을 본다. 정한 시간이 되면 값과 프레임을 적고 닫는다.
        private void LookOpen(TimeSpan now, HudLook hud, FullscreenLook full)
        {
            if (!full.IsOpen)
            {
                // 정한 시간이 되기 전에 닫혔다. 도는 동안 다른 창으로 넘어가면 그렇게 된다.
                _closedEarly = true;
                EndOpen(now, hud, full);
                LookClosed(now, hud, full);
                return;
            }

            _openLooks++;
            var window = full.Window;
            if (window is not null)
            {
                LastWindow = window;
            }

            if (window is null || !window.IsVisible || !window.CoversMonitor)
            {
                _misplacedLooks++;
            }

            if (window is null || !window.IsTopmost)
            {
                _notTopmostLooks++;
            }

            if (window is { IsForeground: true })
            {
                _becameForeground = true;
            }

            if (hud.Window is { IsVisible: true })
            {
                _overlayShownLooks++;
            }

            _expected = FullscreenChecks.Expected(CollectMode.Full, hud.AgendaConfigured, full.WeatherConfigured);
            _subscribed = hud.Subscribed;
            if (!OverlayChecks.SameSet(hud.Subscribed, _expected))
            {
                _wrongSourceLooks++;
                _wrongSubscribed = hud.Subscribed;
            }

            // 처음 3초는 창을 띄우고 등장 효과를 돌리는 때라서 CPU 사용률에서도 뺀다.
            var elapsed = now - _openedAt;
            if (!Cpu.IsStarted && elapsed >= FrameStats.Warmup)
            {
                Cpu.Start(hud);
            }

            if (elapsed >= _duration)
            {
                EndOpen(now, hud, full);
                _host.RequestFullscreen(false);
            }
        }

        // 닫기 직전의 값과 프레임을 적어 둔다. 닫은 뒤에는 더한 항목을 더 읽지 않는다.
        private void EndOpen(TimeSpan now, HudLook hud, FullscreenLook full)
        {
            Cpu.Stop(hud);
            _frames = full.Frames;
            _hotkeyRegistered = full.HotkeyRegistered;
            SensorsConnected = hud.SensorsConnected;

            var store = _host.Store;
            var missing = new List<string>();
            AddUnlessOk(missing, "cpu cores", store, MetricKeys.CpuCores);
            AddUnlessOk(missing, "disks", store, MetricKeys.Disks);
            AddUnlessOk(missing, "ping", store, MetricKeys.Ping);
            AddUnlessOk(missing, "processes", store, MetricKeys.Processes);
            Fans = store.TryGetLatest(MetricKeys.Sensors, out var sensors) && sensors.IsOk && sensors.Value is { } panel
                ? panel.Fans.Count
                : 0;
            if (Fans == 0)
            {
                missing.Add("fan speed");
            }

            // 날씨는 설정에 좌표가 있을 때만 본다.
            if (full.WeatherConfigured)
            {
                AddUnlessOk(missing, "weather", store, MetricKeys.Weather);
            }

            // 미디어는 있는지만 적고 판정하지 않는다. 재생 중인 것이 없을 수 있다.
            MediaPresent = store.TryGetLatest(MetricKeys.Media, out var media)
                && media.IsOk
                && media.Value is { } info
                && (info.Title.Length > 0 || info.Artist.Length > 0);

            _missingValues = missing;
            _closedAt = now;
            _step = Step.Closing;
        }

        // 닫은 뒤: 오버레이가 다시 보이고 읽는 항목이 오버레이의 것으로 돌아오는지 본다. 둘 다 돌아왔거나 3초가 지나면 끝낸다.
        private void LookClosed(TimeSpan now, HudLook hud, FullscreenLook full)
        {
            var since = now - _closedAt;
            if (!full.IsOpen && since <= FullscreenChecks.RestoreLimit)
            {
                if (_overlayBack is null && hud.Window is { IsVisible: true })
                {
                    _overlayBack = since.TotalSeconds;
                }

                var overlay = FullscreenChecks.Expected(CollectMode.Overlay, hud.AgendaConfigured, full.WeatherConfigured);
                if (_sourcesBack is null && OverlayChecks.SameSet(hud.Subscribed, overlay))
                {
                    _sourcesBack = since.TotalSeconds;
                }
            }

            if ((_overlayBack is not null && _sourcesBack is not null) || since >= FullscreenChecks.RestoreLimit)
            {
                Finish();
            }
        }

        private void Finish()
        {
            _step = Step.Done;
            Finished = true;
            _host.RequestExit();
        }

        private static void AddUnlessOk<T>(List<string> missing, string name, SnapshotStore store, MetricKey<T> key)
        {
            if (!store.TryGetLatest(key, out var reading) || !reading.IsOk)
            {
                missing.Add(name);
            }
        }
    }
}
