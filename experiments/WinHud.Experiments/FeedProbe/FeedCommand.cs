using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WinHud.Core.Metrics;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;
using WinHud.Sources.Windows;

namespace WinHud.Experiments.FeedProbe;

/// <summary>
/// 센서 도우미가 보내는 값을 HUD가 받는 방식 그대로 받아 본다. 설치된 도우미에는 관리자 권한 없이 돌린다.
/// 결과 파일에는 센서의 id와 이름, 값만 들어간다. 계정 이름이나 경로는 넣지 않는다.
/// </summary>
internal static class FeedCommand
{
    private static readonly TimeSpan RestartPause = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan HelperStartPause = TimeSpan.FromSeconds(2);

    public static int Run(string[] args)
    {
        var restart = Options.Has(args, "--restart");
        var pipeOnly = Options.Has(args, "--pipe-only");
        var helper = Options.Value(args, "--helper");
        var outPath = Options.Value(args, "--out") ?? Path.Combine("experiments", "results", "feed.txt");
        var seconds = Math.Max(restart ? 30 : 10, Options.Int(args, "--seconds", restart ? 40 : 20));

        var expectedServer = helper is null
            ? SensorPipe.InstalledExecutable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
            : Path.GetFullPath(helper);

        var watch = new Watch();
        var store = new SnapshotStore();
        var feed = new SensorFeed(
            async cancellation =>
            {
                var pipe = await SensorPipeClient.ConnectAsync(SensorPipe.Name, expectedServer, cancellation).ConfigureAwait(false);
                try
                {
                    watch.ServerFound(PipeServerProcess.Id(pipe.SafePipeHandle));
                }
                catch
                {
                    // 연결을 쥔 채로 두면 도우미가 다음 연결을 받지 못한다.
                    await pipe.DisposeAsync().ConfigureAwait(false);
                    throw;
                }

                return pipe;
            },
            new SensorSelector(SensorSettings.None),
            store,
            TimeProvider.System);
        feed.Connected += () => watch.Connected(feed.Messages);
        feed.Disconnected += error => watch.Down(
            error,
            store.TryGetLatest(MetricKeys.Sensors, out var latest) && latest.Status == ReadingStatus.Failed);
        feed.MessageReceived += watch.Received;

        using var self = Process.GetCurrentProcess();
        var selfCpuBefore = self.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        using var child = helper is null ? null : StartHelper(expectedServer);

        int? endExitCode = null;
        int? runExitCode = null;
        double? helperCpuPercent;
        using (var stop = new CancellationTokenSource())
        {
            // 이 명령을 부른 스레드(STA)가 아니라 스레드 풀에서 돌린다. 앱도 화면 스레드 밖에서 돌린다.
            var run = Task.Run(() => feed.RunAsync(stop.Token));
            if (restart)
            {
                Thread.Sleep(TimeSpan.FromSeconds(seconds / 4.0));
                endExitCode = Schtasks("/End", "/TN", SensorPipe.TaskName);
                Thread.Sleep(RestartPause);
                runExitCode = Schtasks("/Run", "/TN", SensorPipe.TaskName);
            }

            var left = TimeSpan.FromSeconds(seconds) - clock.Elapsed;
            if (left > TimeSpan.Zero)
            {
                Thread.Sleep(left);
            }

            helperCpuPercent = watch.HelperCpuPercent();
            stop.Cancel();
            run.GetAwaiter().GetResult();
        }

        // 직접 띄운 도우미가 스스로 끝나 있었다면 그 종료 코드가 원인을 알려 준다(3: 관리자 권한 아님, 4: 파이프 이름이 이미 있음).
        int? helperExitCode = null;
        if (child is not null)
        {
            if (child.HasExited)
            {
                helperExitCode = child.ExitCode;
            }

            child.Kill();
            child.WaitForExit();
        }

        self.Refresh();
        var selfCpuPercent = (self.TotalProcessorTime - selfCpuBefore).TotalSeconds
            / (clock.Elapsed.TotalSeconds * Environment.ProcessorCount) * 100.0;

        var panel = store.TryGetLastOk(MetricKeys.Sensors, out var lastOk) ? lastOk.Value : null;
        var restarted = endExitCode is { } end && runExitCode is { } start
            ? new FeedRestart(end, start, watch.FailedReadingSeen, feed.Messages - watch.MessagesAtLastConnect)
            : null;
        var seen = new FeedObservation(
            watch.Connects,
            watch.FirstError,
            feed.Messages,
            feed.InvalidLines,
            watch.AverageIntervalSeconds(),
            panel?.CpuTemperature is not null,
            panel?.GpuTemperature is not null,
            panel?.Fans.Count ?? 0,
            helperCpuPercent,
            restarted);
        var problems = FeedChecks.Problems(seen, pipeOnly);

        var report = new ProbeReport("feed", DateTimeOffset.Now);
        report.Add("seconds", Number(seconds));
        report.Add("server", helper is null ? "installed helper" : "helper given on the command line");
        report.Add("pipeOnly", pipeOnly ? "yes" : "no");
        report.Add("connects", Number(seen.Connects));
        report.Add("firstError", seen.FirstError ?? "none");
        report.Add("messages", Number(seen.Messages));
        report.Add("invalidLines", Number(seen.InvalidLines));
        report.Add("intervalAverageSeconds", Fixed(seen.AverageIntervalSeconds, "0.00"));
        report.Add("intervalMaxSeconds", Fixed(watch.MaxIntervalSeconds(), "0.00"));

        var sensors = watch.LastMessage?.Sensors ?? Array.Empty<SensorSample>();
        report.Add("sensors", Number(sensors.Count));
        foreach (var sensor in sensors)
        {
            report.Add(
                "sensor",
                $"{sensor.Id} | {Lower(sensor.Source)} | {sensor.Device} | {sensor.Name} | {Lower(sensor.Kind)} | {Fixed(sensor.Value, "0.0")}");
        }

        report.Add("panel.cpuTemperature", Fixed(panel?.CpuTemperature, "0.0"));
        report.Add("panel.gpuTemperature", Fixed(panel?.GpuTemperature, "0.0"));
        foreach (var row in panel?.Temperatures ?? Array.Empty<SensorRow>())
        {
            report.Add("panel.temperature", $"{row.Label} | {row.Id} | {Fixed(row.Value, "0.0")}");
        }

        foreach (var row in panel?.Fans ?? Array.Empty<SensorRow>())
        {
            report.Add("panel.fan", $"{row.Label} | {row.Id} | {Fixed(row.Value, "0.0")}");
        }

        if (helperExitCode is { } exitCode)
        {
            report.Add("helperExitedEarly", Number(exitCode));
        }

        report.Add("helperCpuPercent", Fixed(seen.HelperCpuPercent, "0.00"));
        report.Add("selfCpuPercent", selfCpuPercent);
        if (restarted is not null)
        {
            report.Add("restart.endExitCode", Number(restarted.EndExitCode));
            report.Add("restart.runExitCode", Number(restarted.RunExitCode));
            report.Add("restart.failedReadingSeen", restarted.FailedReadingSeen ? "yes" : "no");
            report.Add("restart.messagesAfterReconnect", Number(restarted.MessagesAfterReconnect));
        }

        foreach (var problem in problems)
        {
            report.Add("problem", problem);
        }

        report.Add("verdict", problems.Count == 0 ? "PASS" : "FAIL");
        report.Save(outPath);
        Console.Write(report.ToText());

        return problems.Count == 0 ? Commands.Ok : Commands.NotMet;
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Fixed(double? value, string format) =>
        value is { } number ? number.ToString(format, CultureInfo.InvariantCulture) : "none";

    private static string Lower<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static Process StartHelper(string path)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false };
        start.ArgumentList.Add("run");
        var process = Process.Start(start)!;

        // 도우미가 파이프를 만들 시간을 준다. 첫 연결이 실패하면 5초 뒤에야 다시 해 본다.
        Thread.Sleep(HelperStartPause);
        return process;
    }

    private static int Schtasks(params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode;
    }

    /// <summary>받는 쪽 스레드에서 일어난 일을 모은다.</summary>
    private sealed class Watch
    {
        private readonly object _gate = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly List<double> _arrivals = new();
        private int _connects;
        private string? _firstError;
        private bool _failedReadingSeen;
        private long _messagesAtLastConnect;
        private SensorMessage? _lastMessage;
        private int? _helperId;
        private TimeSpan _helperCpuAtConnect;
        private TimeSpan _helperSeenAt;

        public int Connects
        {
            get
            {
                lock (_gate)
                {
                    return _connects;
                }
            }
        }

        public string? FirstError
        {
            get
            {
                lock (_gate)
                {
                    return _firstError;
                }
            }
        }

        public bool FailedReadingSeen
        {
            get
            {
                lock (_gate)
                {
                    return _failedReadingSeen;
                }
            }
        }

        public long MessagesAtLastConnect
        {
            get
            {
                lock (_gate)
                {
                    return _messagesAtLastConnect;
                }
            }
        }

        public SensorMessage? LastMessage
        {
            get
            {
                lock (_gate)
                {
                    return _lastMessage;
                }
            }
        }

        /// <summary>연결한 파이프의 서버 프로세스를 기억한다. 도우미의 CPU 사용률을 재는 기준이다.</summary>
        public void ServerFound(int processId)
        {
            var cpu = PipeServerProcess.CpuTime(processId);
            lock (_gate)
            {
                _helperId = processId;
                _helperCpuAtConnect = cpu;
                _helperSeenAt = _clock.Elapsed;
            }
        }

        public void Connected(long messagesSoFar)
        {
            lock (_gate)
            {
                _connects++;
                _messagesAtLastConnect = messagesSoFar;
            }
        }

        // 예외의 종류만 남긴다. 메시지는 남기지 않는다.
        public void Down(Exception? error, bool latestReadingFailed)
        {
            lock (_gate)
            {
                _firstError ??= error?.GetType().Name;
                _failedReadingSeen |= latestReadingFailed;
            }
        }

        public void Received(SensorMessage message)
        {
            lock (_gate)
            {
                _arrivals.Add(_clock.Elapsed.TotalSeconds);
                _lastMessage = message;
            }
        }

        public double? AverageIntervalSeconds()
        {
            lock (_gate)
            {
                return _arrivals.Count < 2 ? null : (_arrivals[^1] - _arrivals[0]) / (_arrivals.Count - 1);
            }
        }

        public double? MaxIntervalSeconds()
        {
            lock (_gate)
            {
                return _arrivals.Count < 2 ? null : _arrivals.Zip(_arrivals.Skip(1), (earlier, later) => later - earlier).Max();
            }
        }

        /// <summary>마지막으로 연결한 도우미가 연결된 뒤로 쓴 CPU 시간의 비율. 모든 논리 프로세서를 100%로 본다.</summary>
        public double? HelperCpuPercent()
        {
            int id;
            TimeSpan cpuAtConnect;
            TimeSpan seenAt;
            lock (_gate)
            {
                if (_helperId is not { } known)
                {
                    return null;
                }

                id = known;
                cpuAtConnect = _helperCpuAtConnect;
                seenAt = _helperSeenAt;
            }

            try
            {
                var used = PipeServerProcess.CpuTime(id) - cpuAtConnect;
                var elapsed = _clock.Elapsed - seenAt;
                return used.TotalSeconds / (elapsed.TotalSeconds * Environment.ProcessorCount) * 100.0;
            }
            catch (Win32Exception)
            {
                // 도우미가 이미 끝났다.
                return null;
            }
        }
    }
}
