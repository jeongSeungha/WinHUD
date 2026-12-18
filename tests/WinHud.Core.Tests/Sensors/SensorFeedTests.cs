using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;
using WinHud.Core.Sensors;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Sensors;

public class SensorFeedTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static readonly string Line = new SensorMessage(
        Start,
        new[] { new SensorSample("c1", SensorKind.Temperature, SensorSource.Cpu, "CPU", "Core", 63.1) }).ToLine() + "\n";

    private readonly FakeTimeProvider _time = new(Start);
    private readonly SnapshotStore _store = new();

    private SensorFeed Feed(Func<CancellationToken, Task<Stream>> connect) =>
        new(connect, new SensorSelector(SensorSettings.None), _store, _time);

    private bool LatestIs(ReadingStatus status) =>
        _store.TryGetLatest(MetricKeys.Sensors, out var reading) && reading.Status == status;

    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    // 가짜 시계를 1초씩 돌리면서 조건이 될 때까지 기다린다.
    private async Task AdvanceUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Publishes_the_selected_panel_for_each_message()
    {
        var stream = new ScriptedStream();
        var feed = Feed(_ => Task.FromResult<Stream>(stream));
        SensorMessage? received = null;
        feed.MessageReceived += message => received = message;
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Send(Line);
        await Until(() => received is not null);
        stop.Cancel();
        await run;

        Assert.True(_store.TryGetLatest(MetricKeys.Sensors, out var reading));
        Assert.True(reading.IsOk);
        Assert.Equal(63.1, reading.Value!.CpuTemperature);
        Assert.Equal(Start, reading.Time);
        Assert.Equal(1, feed.Messages);
        Assert.Equal("c1", Assert.Single(received!.Sensors).Id);
    }

    [Fact]
    public async Task Skips_lines_that_are_not_messages()
    {
        var stream = new ScriptedStream();
        var feed = Feed(_ => Task.FromResult<Stream>(stream));
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Send("not json\n" + Line);
        await Until(() => LatestIs(ReadingStatus.Ok));
        stop.Cancel();
        await run;

        Assert.Equal(1, feed.Messages);
        Assert.Equal(1, feed.InvalidLines);
    }

    [Fact]
    public async Task Counts_a_line_over_the_length_limit_as_invalid()
    {
        var stream = new ScriptedStream();
        var feed = Feed(_ => Task.FromResult<Stream>(stream));
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Send(new string('x', SensorMessage.MaxLineLength + 1) + "\n" + Line);
        await Until(() => LatestIs(ReadingStatus.Ok));
        stop.Cancel();
        await run;

        Assert.Equal(1, feed.Messages);
        Assert.Equal(1, feed.InvalidLines);
    }

    [Fact]
    public async Task Publishes_a_failed_reading_when_the_connection_ends()
    {
        var stream = new ScriptedStream();
        var feed = Feed(_ => Task.FromResult<Stream>(stream));
        var downs = 0;
        Exception? reported = new InvalidOperationException("not reported yet");
        feed.Disconnected += error =>
        {
            reported = error;
            Interlocked.Increment(ref downs);
        };
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Send(Line);
        await Until(() => LatestIs(ReadingStatus.Ok));
        stream.End();
        await Until(() => Volatile.Read(ref downs) == 1);
        stop.Cancel();
        await run;

        Assert.True(LatestIs(ReadingStatus.Failed));
        Assert.True(_store.TryGetLastOk(MetricKeys.Sensors, out _));
        Assert.Null(reported);
    }

    [Fact]
    public async Task Reports_the_error_of_a_broken_connection()
    {
        var stream = new ScriptedStream();
        var feed = Feed(_ => Task.FromResult<Stream>(stream));
        var downs = 0;
        Exception? reported = null;
        feed.Disconnected += error =>
        {
            reported = error;
            Interlocked.Increment(ref downs);
        };
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Break();
        await Until(() => Volatile.Read(ref downs) == 1);
        stop.Cancel();
        await run;

        Assert.IsType<IOException>(reported);
        Assert.True(LatestIs(ReadingStatus.Failed));
    }

    [Fact]
    public async Task Reconnects_after_the_retry_delay()
    {
        var first = new ScriptedStream();
        var second = new ScriptedStream();
        var attempts = new List<DateTimeOffset>();
        var feed = Feed(_ =>
        {
            lock (attempts)
            {
                attempts.Add(_time.GetUtcNow());
                return Task.FromResult<Stream>(attempts.Count == 1 ? first : second);
            }
        });
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        first.End();
        second.Send(Line);
        await AdvanceUntil(() => LatestIs(ReadingStatus.Ok));
        stop.Cancel();
        await run;

        lock (attempts)
        {
            Assert.Equal(2, attempts.Count);
            Assert.True(attempts[1] - attempts[0] >= SensorFeed.RetryDelay);
        }
    }

    [Fact]
    public async Task Reports_a_failed_connection_once_and_keeps_trying()
    {
        var stream = new ScriptedStream();
        var attempts = 0;
        var downs = 0;
        Exception? reported = null;
        var feed = Feed(_ =>
            Interlocked.Increment(ref attempts) <= 2
                ? Task.FromException<Stream>(new TimeoutException())
                : Task.FromResult<Stream>(stream));
        feed.Disconnected += error =>
        {
            reported = error;
            Interlocked.Increment(ref downs);
        };
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stream.Send(Line);
        await AdvanceUntil(() => LatestIs(ReadingStatus.Ok));
        stop.Cancel();
        await run;

        Assert.Equal(3, Volatile.Read(ref attempts));
        Assert.Equal(1, Volatile.Read(ref downs));
        Assert.IsType<TimeoutException>(reported);
        Assert.Equal(
            new[] { ReadingStatus.Failed, ReadingStatus.Ok },
            _store.History(MetricKeys.Sensors).Select(reading => reading.Status));
    }

    [Fact]
    public async Task Stops_while_reading_when_cancelled()
    {
        var feed = Feed(_ => Task.FromResult<Stream>(new ScriptedStream()));
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stop.Cancel();

        await run.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Stops_while_waiting_to_reconnect_when_cancelled()
    {
        var feed = Feed(_ => Task.FromException<Stream>(new TimeoutException()));
        using var stop = new CancellationTokenSource();

        var run = feed.RunAsync(stop.Token);
        stop.Cancel();

        await run.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
