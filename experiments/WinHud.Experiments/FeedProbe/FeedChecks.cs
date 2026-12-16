namespace WinHud.Experiments.FeedProbe;

/// <summary>받는 도중에 도우미를 멈췄다가 다시 시작해서 본 것.</summary>
public sealed record FeedRestart(int EndExitCode, int RunExitCode, bool FailedReadingSeen, long MessagesAfterReconnect);

/// <summary>`feed` 명령이 받는 동안 본 것.</summary>
public sealed record FeedObservation(
    int Connects,
    string? FirstError,
    long Messages,
    long InvalidLines,
    double? AverageIntervalSeconds,
    bool HasCpuTemperature,
    bool HasGpuTemperature,
    int Fans,
    double? HelperCpuPercent,
    FeedRestart? Restart);

/// <summary>본 것이 설계대로인지 본다. 문제가 하나도 없어야 통과다.</summary>
public static class FeedChecks
{
    public const int MinMessages = 3;

    public static IReadOnlyList<string> Problems(FeedObservation seen, bool pipeOnly)
    {
        var problems = new List<string>();
        if (seen.Connects == 0)
        {
            // 연결하지 못했으면 나머지는 볼 것이 없다.
            problems.Add("pipe: never connected" + (seen.FirstError is null ? "" : $" ({seen.FirstError})"));
            return problems;
        }

        if (seen.Messages < MinMessages)
        {
            problems.Add($"messages: only {seen.Messages} received");
        }

        if (seen.InvalidLines > 0)
        {
            problems.Add($"messages: {seen.InvalidLines} lines were discarded");
        }

        if (seen.Restart is { } restart)
        {
            AddRestartProblems(seen, restart, problems);
        }
        else if (seen.AverageIntervalSeconds is < 1.5 or > 3.0)
        {
            problems.Add("messages: the interval is not about 2 seconds");
        }

        if (!pipeOnly)
        {
            if (!seen.HasCpuTemperature)
            {
                problems.Add("sensors: no cpu temperature");
            }

            if (!seen.HasGpuTemperature)
            {
                problems.Add("sensors: no gpu temperature");
            }

            if (seen.Fans == 0)
            {
                problems.Add("sensors: no fan");
            }
        }

        if (seen.HelperCpuPercent is >= 1.0)
        {
            problems.Add("helper: cpu use is 1% or more");
        }

        return problems;
    }

    private static void AddRestartProblems(FeedObservation seen, FeedRestart restart, List<string> problems)
    {
        if (restart.EndExitCode != 0)
        {
            problems.Add($"restart: stopping the task failed (schtasks exit code {restart.EndExitCode})");
        }

        if (restart.RunExitCode != 0)
        {
            problems.Add($"restart: starting the task failed (schtasks exit code {restart.RunExitCode})");
        }

        if (!restart.FailedReadingSeen)
        {
            problems.Add("restart: the reading did not fail while the helper was stopped");
        }

        if (seen.Connects < 2)
        {
            problems.Add("restart: did not reconnect");
        }
        else if (restart.MessagesAfterReconnect < 2)
        {
            problems.Add($"restart: only {restart.MessagesAfterReconnect} messages after reconnecting");
        }
    }
}
