using Microsoft.Extensions.Time.Testing;
using WinHud.Experiments.CalendarProbe;

namespace WinHud.Experiments.Tests;

public class PublishWatchTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(45);
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(30);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

    /// <summary>기다리는 대신 가짜 시계를 그만큼 돌린다.</summary>
    private Task Delay(TimeSpan duration, CancellationToken cancellationToken)
    {
        _time.Advance(duration);
        return Task.CompletedTask;
    }

    /// <summary>몇 번째 확인인지(1부터)를 받아 찾았는지 돌려주는 함수로 감시를 돌린다.</summary>
    private Task<WatchResult> Run(Func<int, bool> foundOnPoll, CancellationToken cancellationToken = default)
    {
        var poll = 0;
        return PublishWatch.RunAsync(_ => Task.FromResult(foundOnPoll(++poll)), Delay, _time, Interval, Timeout, cancellationToken);
    }

    [Fact]
    public async Task Found_on_the_first_poll_takes_no_time()
    {
        var result = await Run(_ => true);

        Assert.Equal(new WatchResult(true, TimeSpan.Zero, 1, 0), result);
        Assert.True(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Found_on_a_later_poll_reports_the_time_waited()
    {
        var result = await Run(poll => poll == 4);

        Assert.Equal(new WatchResult(true, TimeSpan.FromMinutes(3), 4, 0), result);
    }

    [Fact]
    public async Task Found_exactly_at_the_limit_is_within_it()
    {
        var result = await Run(poll => poll == 31);

        Assert.Equal(TimeSpan.FromMinutes(30), result.Elapsed);
        Assert.True(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Found_after_the_limit_is_not_within_it()
    {
        var result = await Run(poll => poll == 32);

        Assert.True(result.Found);
        Assert.Equal(TimeSpan.FromMinutes(31), result.Elapsed);
        Assert.False(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Never_found_stops_at_the_timeout()
    {
        var result = await Run(_ => false);

        Assert.Equal(new WatchResult(false, Timeout, 46, 0), result);
        Assert.False(result.WithinLimit(Limit));
    }

    [Fact]
    public async Task Failed_polls_are_counted_and_do_not_stop_the_watch()
    {
        var result = await Run(poll => poll switch
        {
            1 => throw new HttpRequestException("down"),
            2 => throw new FormatException("not a calendar"),
            3 => throw new TaskCanceledException("timed out"),
            _ => true,
        });

        Assert.Equal(new WatchResult(true, TimeSpan.FromMinutes(3), 4, 3), result);
    }

    [Fact]
    public async Task Cancellation_stops_the_watch()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(_ => false, cancellation.Token));
    }
}
