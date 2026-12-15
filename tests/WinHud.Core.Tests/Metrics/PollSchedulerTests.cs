using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class PollSchedulerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _time = new(Start);

    private sealed class FakeSource : IMetricSource
    {
        private int _polls;

        public FakeSource(string name, TimeSpan interval)
        {
            Name = name;
            Interval = interval;
        }

        public string Name { get; }
        public TimeSpan Interval { get; }
        public int Polls => Volatile.Read(ref _polls);
        public int FailedPublished { get; private set; }
        public int UnsupportedPublished { get; private set; }
        public Exception? Error { get; set; }
        public TaskCompletionSource? Gate { get; set; }

        public async Task PollAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _polls);
            if (Gate is { } gate)
            {
                await gate.Task;
            }

            if (Error is { } error)
            {
                throw error;
            }
        }

        public void PublishFailed() => FailedPublished++;

        public void PublishUnsupported() => UnsupportedPublished++;
    }

    private PollScheduler SchedulerFor(FakeSource source) => new(new IMetricSource[] { source }, _time);

    [Fact]
    public async Task Unsubscribed_source_is_not_polled()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);

        await scheduler.TickAsync();

        Assert.Equal(0, source.Polls);
    }

    [Fact]
    public async Task Subscribed_source_is_polled_on_the_first_tick()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");

        await scheduler.TickAsync();

        Assert.Equal(1, source.Polls);
    }

    [Fact]
    public async Task Source_is_polled_again_only_after_its_interval()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        _time.Advance(TimeSpan.FromMilliseconds(900));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public async Task Failure_is_published_reported_and_retried_with_doubling_delay()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1)) { Error = new InvalidOperationException("boom") };
        var scheduler = SchedulerFor(source);
        var reported = new List<string>();
        scheduler.PollFailed += (name, _) => reported.Add(name);
        using var subscription = scheduler.Subscribe("cpu");

        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);
        Assert.Equal(1, source.FailedPublished);
        Assert.Equal(new List<string> { "cpu" }, reported);

        _time.Advance(TimeSpan.FromMilliseconds(1900));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(3900));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        await scheduler.TickAsync();
        Assert.Equal(3, source.Polls);
        Assert.Equal(3, source.FailedPublished);
    }

    [Fact]
    public async Task Success_after_failures_returns_to_the_normal_interval()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1)) { Error = new InvalidOperationException("boom") };
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        source.Error = null;
        _time.Advance(TimeSpan.FromSeconds(2));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(3, source.Polls);
    }

    [Fact]
    public async Task Unsupported_source_is_published_once_and_never_polled_again()
    {
        var source = new FakeSource("gpu", TimeSpan.FromSeconds(1)) { Error = new NotSupportedException() };
        var scheduler = SchedulerFor(source);
        var reported = new List<string>();
        scheduler.PollFailed += (name, _) => reported.Add(name);
        using var subscription = scheduler.Subscribe("gpu");

        await scheduler.TickAsync();
        _time.Advance(TimeSpan.FromMinutes(10));
        await scheduler.TickAsync();

        Assert.Equal(1, source.Polls);
        Assert.Equal(1, source.UnsupportedPublished);
        Assert.Equal(0, source.FailedPublished);
        Assert.Empty(reported);
    }

    [Fact]
    public async Task Polling_stops_when_the_last_subscription_is_disposed()
    {
        var source = new FakeSource("cpu", TimeSpan.FromSeconds(1));
        var scheduler = SchedulerFor(source);
        var first = scheduler.Subscribe("cpu");
        var second = scheduler.Subscribe("cpu");
        await scheduler.TickAsync();

        first.Dispose();
        first.Dispose();
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);

        second.Dispose();
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public async Task A_poll_still_running_is_not_started_twice()
    {
        var gate = new TaskCompletionSource();
        var source = new FakeSource("ping", TimeSpan.FromSeconds(1)) { Gate = gate };
        var scheduler = SchedulerFor(source);
        using var subscription = scheduler.Subscribe("ping");

        var firstTick = scheduler.TickAsync();
        _time.Advance(TimeSpan.FromSeconds(5));
        await scheduler.TickAsync();
        Assert.Equal(1, source.Polls);

        gate.SetResult();
        await firstTick;
        source.Gate = null;
        _time.Advance(TimeSpan.FromSeconds(1));
        await scheduler.TickAsync();
        Assert.Equal(2, source.Polls);
    }

    [Fact]
    public void Subscribing_to_an_unknown_source_is_rejected()
    {
        var scheduler = SchedulerFor(new FakeSource("cpu", TimeSpan.FromSeconds(1)));

        Assert.Throws<ArgumentException>(() => scheduler.Subscribe("nope"));
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(1, 2, 4)]
    [InlineData(1, 5, 32)]
    [InlineData(1, 6, 60)]
    [InlineData(1, 40, 60)]
    [InlineData(5, 3, 40)]
    [InlineData(900, 1, 60)]
    public void Retry_delay_doubles_per_failure_and_is_capped_at_one_minute(int intervalSeconds, int failures, int expectedSeconds)
    {
        var delay = PollScheduler.RetryDelay(TimeSpan.FromSeconds(intervalSeconds), failures);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), delay);
    }

    [Fact]
    public async Task RunAsync_polls_subscribed_sources_until_cancelled()
    {
        var source = new FakeSource("cpu", TimeSpan.FromHours(1));
        var scheduler = new PollScheduler(new IMetricSource[] { source }, TimeProvider.System);
        using var subscription = scheduler.Subscribe("cpu");
        using var cancellation = new CancellationTokenSource();

        var run = scheduler.RunAsync(cancellation.Token);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (source.Polls == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        cancellation.Cancel();
        await run;

        Assert.Equal(1, source.Polls);
    }
}
