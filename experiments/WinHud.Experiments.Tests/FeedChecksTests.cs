using WinHud.Experiments.FeedProbe;

namespace WinHud.Experiments.Tests;

public class FeedChecksTests
{
    private static readonly FeedObservation Good = new(
        Connects: 1,
        FirstError: null,
        Messages: 10,
        InvalidLines: 0,
        AverageIntervalSeconds: 2.0,
        HasCpuTemperature: true,
        HasGpuTemperature: true,
        Fans: 4,
        HelperCpuPercent: 0.1,
        Restart: null);

    private static readonly FeedObservation GoodRestart = Good with
    {
        Connects = 2,
        AverageIntervalSeconds = 4.0,
        Restart = new FeedRestart(EndExitCode: 0, RunExitCode: 0, FailedReadingSeen: true, MessagesAfterReconnect: 8),
    };

    [Fact]
    public void A_healthy_run_has_no_problems()
    {
        Assert.Empty(FeedChecks.Problems(Good, pipeOnly: false));
    }

    [Fact]
    public void Never_connecting_is_reported_alone_with_the_first_error()
    {
        var seen = Good with { Connects = 0, FirstError = "TimeoutException", Messages = 0, HasCpuTemperature = false };

        var problem = Assert.Single(FeedChecks.Problems(seen, pipeOnly: false));

        Assert.Equal("pipe: never connected (TimeoutException)", problem);
    }

    [Fact]
    public void Too_few_messages_is_a_problem()
    {
        var problems = FeedChecks.Problems(Good with { Messages = FeedChecks.MinMessages - 1 }, pipeOnly: false);

        Assert.Equal("messages: only 2 received", Assert.Single(problems));
    }

    [Fact]
    public void Invalid_lines_are_a_problem()
    {
        var problems = FeedChecks.Problems(Good with { InvalidLines = 2 }, pipeOnly: false);

        Assert.Equal("messages: 2 lines were discarded", Assert.Single(problems));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(3.5)]
    public void An_interval_far_from_two_seconds_is_a_problem(double interval)
    {
        var problems = FeedChecks.Problems(Good with { AverageIntervalSeconds = interval }, pipeOnly: false);

        Assert.Equal("messages: the interval is not about 2 seconds", Assert.Single(problems));
    }

    [Fact]
    public void Missing_sensors_are_problems_on_the_real_pc()
    {
        var seen = Good with { HasCpuTemperature = false, HasGpuTemperature = false, Fans = 0 };

        Assert.Equal(
            new[] { "sensors: no cpu temperature", "sensors: no gpu temperature", "sensors: no fan" },
            FeedChecks.Problems(seen, pipeOnly: false));
    }

    [Fact]
    public void Missing_sensors_are_ignored_on_a_machine_without_sensors()
    {
        var seen = Good with { HasCpuTemperature = false, HasGpuTemperature = false, Fans = 0 };

        Assert.Empty(FeedChecks.Problems(seen, pipeOnly: true));
    }

    [Fact]
    public void Helper_cpu_use_of_one_percent_or_more_is_a_problem()
    {
        var problems = FeedChecks.Problems(Good with { HelperCpuPercent = 1.0 }, pipeOnly: false);

        Assert.Equal("helper: cpu use is 1% or more", Assert.Single(problems));
    }

    [Fact]
    public void A_healthy_restart_run_has_no_problems()
    {
        Assert.Empty(FeedChecks.Problems(GoodRestart, pipeOnly: false));
    }

    [Fact]
    public void A_restart_command_that_fails_is_a_problem()
    {
        var seen = GoodRestart with { Restart = GoodRestart.Restart! with { EndExitCode = 1, RunExitCode = 5 } };

        Assert.Equal(
            new[]
            {
                "restart: stopping the task failed (schtasks exit code 1)",
                "restart: starting the task failed (schtasks exit code 5)",
            },
            FeedChecks.Problems(seen, pipeOnly: false));
    }

    [Fact]
    public void A_restart_without_a_failed_reading_is_a_problem()
    {
        var seen = GoodRestart with { Restart = GoodRestart.Restart! with { FailedReadingSeen = false } };

        Assert.Equal(
            "restart: the reading did not fail while the helper was stopped",
            Assert.Single(FeedChecks.Problems(seen, pipeOnly: false)));
    }

    [Fact]
    public void A_restart_that_does_not_reconnect_is_a_problem()
    {
        var seen = GoodRestart with { Connects = 1 };

        Assert.Equal("restart: did not reconnect", Assert.Single(FeedChecks.Problems(seen, pipeOnly: false)));
    }

    [Fact]
    public void A_restart_with_no_messages_after_reconnecting_is_a_problem()
    {
        var seen = GoodRestart with { Restart = GoodRestart.Restart! with { MessagesAfterReconnect = 1 } };

        Assert.Equal(
            "restart: only 1 messages after reconnecting",
            Assert.Single(FeedChecks.Problems(seen, pipeOnly: false)));
    }
}
