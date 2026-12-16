using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WinHud.Core.Metrics;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.Experiments.CollectProbe;

/// <summary>일반 권한 수집기 열 개를 실제로 몇 초 돌려 값을 찍는다. 관리자 권한 없이 돌린다.</summary>
internal static class CollectCommand
{
    public static int Run(string[] args)
    {
        var showPrivate = Options.Has(args, "--show-private");
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "collect.txt");
        var seconds = Math.Max(3, Options.Int(args, "--seconds", 30));
        var pingHost = Options.Value(args, "--ping") ?? HudSettings.Default.PingHost;

        var store = new SnapshotStore();
        var failures = new ConcurrentDictionary<string, string>();
        using var self = Process.GetCurrentProcess();
        var cpuBefore = self.TotalProcessorTime;
        var clock = Stopwatch.StartNew();

        using (var sources = new WindowsSources(store, TimeProvider.System, pingHost))
        {
            var scheduler = new PollScheduler(sources.All, TimeProvider.System);

            // 예외의 종류만 남긴다. 메시지는 남기지 않는다.
            scheduler.PollFailed += (name, error) => failures[name] = error.GetType().Name;

            var subscriptions = sources.All.Select(source => scheduler.Subscribe(source.Name)).ToList();
            using (var stop = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)))
            {
                // 이 명령을 부른 스레드(STA)가 아니라 스레드 풀에서 돌린다. 앱도 화면 스레드 밖에서 돌린다.
                Task.Run(() => scheduler.RunAsync(stop.Token)).GetAwaiter().GetResult();
            }

            subscriptions.ForEach(subscription => subscription.Dispose());

            // 멈추는 순간에 돌고 있던 읽기가 끝나기를 잠깐 기다린다.
            Thread.Sleep(500);
        }

        self.Refresh();
        var selfCpuPercent = (self.TotalProcessorTime - cpuBefore).TotalSeconds
            / (clock.Elapsed.TotalSeconds * Environment.ProcessorCount) * 100.0;

        var values = CollectValues.From(store);
        var problems = CollectChecks.Problems(values, Environment.ProcessorCount);

        var report = new ProbeReport("collect", DateTimeOffset.Now);
        report.Add("seconds", seconds.ToString(CultureInfo.InvariantCulture));
        report.Add("processors", Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture));
        report.Add("pingHost", pingHost);
        foreach (var line in CollectLines.Public(values))
        {
            report.Add(line.Key, line.Value);
        }

        void AddStatus<T>(MetricKey<T> key) => report.Add("status." + key.Name, Status(store, key, failures));

        AddStatus(MetricKeys.CpuTotal);
        AddStatus(MetricKeys.CpuCores);
        AddStatus(MetricKeys.Memory);
        AddStatus(MetricKeys.Gpu);
        AddStatus(MetricKeys.Disks);
        AddStatus(MetricKeys.Network);
        AddStatus(MetricKeys.Ping);
        AddStatus(MetricKeys.Processes);
        AddStatus(MetricKeys.ActiveWindow);
        AddStatus(MetricKeys.Media);

        // 수집기 열 개를 모두 켠 값이다. 오버레이 상태에서는 이보다 적게 읽는다.
        report.Add("selfCpuPercent", selfCpuPercent);
        foreach (var problem in problems)
        {
            report.Add("problem", problem);
        }

        report.Add("verdict", problems.Count == 0 ? "PASS" : "FAIL");

        Console.Write(report.ToText());
        if (showPrivate)
        {
            Console.WriteLine("--- 아래 값은 화면에만 찍는다. 결과 파일은 쓰지 않았다. ---");
            foreach (var line in CollectLines.Private(values))
            {
                Console.WriteLine(line.Key + ": " + line.Value);
            }
        }
        else
        {
            report.Save(outPath);
        }

        return problems.Count == 0 ? Commands.Ok : Commands.NotMet;
    }

    private static string Status<T>(SnapshotStore store, MetricKey<T> key, ConcurrentDictionary<string, string> failures)
    {
        if (!store.TryGetLatest(key, out var reading))
        {
            return "no reading";
        }

        return reading.Status switch
        {
            ReadingStatus.Ok => "ok",
            ReadingStatus.Unsupported => "unsupported",
            _ => failures.TryGetValue(key.Name, out var error) ? $"failed ({error})" : "failed",
        };
    }
}
