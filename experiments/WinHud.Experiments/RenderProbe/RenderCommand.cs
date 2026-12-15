using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace WinHud.Experiments.RenderProbe;

/// <summary>실험 1: 전체 화면 창을 반투명과 불투명으로 한 번씩 띄워 프레임을 잰다.</summary>
internal static class RenderCommand
{
    /// <summary>설정 `fullscreen.opacity`의 기본값과 같다.</summary>
    private const double BackgroundOpacity = 0.75;

    public static int Run(string[] args)
    {
        var smoke = Options.Has(args, "--smoke");
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "render.txt");
        var warmup = TimeSpan.FromSeconds(smoke ? 1 : 3);
        var measure = TimeSpan.FromSeconds(smoke ? 2 : 20);

        var pending = new Queue<(string Name, bool Transparent)>();
        pending.Enqueue(("transparent", true));
        pending.Enqueue(("opaque", false));
        var shown = new List<(string Name, ProbeWindow Window)>();
        var renderTier = 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        void ShowNext()
        {
            var stopped = shown.Count > 0 && shown[^1].Window.StopReason is not null;
            if (stopped || pending.Count == 0)
            {
                app.Shutdown();
                return;
            }

            var (name, transparent) = pending.Dequeue();
            var window = new ProbeWindow(transparent, BackgroundOpacity, warmup, measure);
            shown.Add((name, window));
            window.Closed += (_, _) => ShowNext();
            window.Show();
            window.Activate();
        }

        app.Startup += (_, _) =>
        {
            renderTier = RenderCapability.Tier >> 16;
            ShowNext();
        };
        app.Run();

        var report = new ProbeReport("render", DateTimeOffset.Now);
        report.Add("os", Environment.OSVersion.VersionString);
        report.Add("renderTier", renderTier.ToString(CultureInfo.InvariantCulture));
        var display = DisplayInfo.Primary();
        report.Add("screenPixels", string.Create(CultureInfo.InvariantCulture, $"{display.Width}x{display.Height}"));
        report.Add("refreshRateHz", display.RefreshHz.ToString(CultureInfo.InvariantCulture));
        report.Add("backgroundOpacity", BackgroundOpacity);
        report.Add("measureSeconds", measure.TotalSeconds, "0");

        var verdict = "ABORTED";
        var stoppedEarly = false;
        foreach (var (name, window) in shown)
        {
            if (window.StopReason is { } reason)
            {
                report.Add(name + ".stopped", reason);
                stoppedEarly = true;
                continue;
            }

            var stats = FrameStats.From(window.Frames);
            report.Add(name + ".dpiScale", window.DpiScale);
            report.Add(name + ".frames", stats.Frames.ToString(CultureInfo.InvariantCulture));
            report.Add(name + ".averageFps", stats.AverageFps, "0.0");
            report.Add(name + ".p99IntervalMs", stats.P99IntervalMs, "0.0");
            report.Add(name + ".maxIntervalMs", stats.MaxIntervalMs, "0.0");
            report.Add(name + ".slowFramePercent", stats.SlowFramePercent);
            report.Add(name + ".pass", stats.Passes ? "yes" : "no");
            if (name == "transparent")
            {
                verdict = stats.Passes ? "PASS" : "FAIL";
            }
        }

        if (stoppedEarly)
        {
            verdict = "ABORTED";
        }

        report.Add("verdict", verdict);
        report.Save(outPath);
        Console.Write(report.ToText());

        return verdict switch
        {
            "PASS" => Commands.Ok,
            "FAIL" => Commands.NotMet,
            _ => Commands.Crashed,
        };
    }
}
