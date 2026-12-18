using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Metrics;

namespace WinHud.Core.Tests.Metrics;

public class MetricSourceTests
{
    private static readonly MetricKey<double> Cpu = new("cpu.total");
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeTimeProvider _time = new(Start);
    private readonly SnapshotStore _store = new();

    private sealed class ScriptedSource : MetricSource<double>
    {
        public ScriptedSource(SnapshotStore store, TimeProvider time)
            : base(Cpu, TimeSpan.FromSeconds(1), store, time)
        {
        }

        public Func<double> Next { get; set; } = () => 0.0;

        protected override Task<double> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Next());
    }

    [Fact]
    public void Name_and_interval_come_from_the_constructor()
    {
        var source = new ScriptedSource(_store, _time);

        Assert.Equal("cpu.total", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Poll_publishes_an_ok_reading_stamped_with_the_current_time()
    {
        var source = new ScriptedSource(_store, _time) { Next = () => 42.0 };
        _time.Advance(TimeSpan.FromSeconds(3));

        await source.PollAsync(CancellationToken.None);

        Assert.True(_store.TryGetLatest(Cpu, out var reading));
        Assert.Equal(MetricReading<double>.Ok(42.0, Start.AddSeconds(3)), reading);
    }

    [Fact]
    public void PublishFailed_and_PublishUnsupported_record_the_status()
    {
        var source = new ScriptedSource(_store, _time);

        source.PublishFailed();
        Assert.True(_store.TryGetLatest(Cpu, out var failed));
        Assert.Equal(ReadingStatus.Failed, failed.Status);

        source.PublishUnsupported();
        Assert.True(_store.TryGetLatest(Cpu, out var unsupported));
        Assert.Equal(ReadingStatus.Unsupported, unsupported.Status);
    }

    [Fact]
    public async Task Scheduler_turns_a_read_error_into_a_failed_reading_and_recovers()
    {
        var source = new ScriptedSource(_store, _time) { Next = () => throw new IOException("counter gone") };
        var scheduler = new PollScheduler(new IMetricSource[] { source }, _time);
        using var subscription = scheduler.Subscribe("cpu.total");

        await scheduler.TickAsync();
        Assert.True(_store.TryGetLatest(Cpu, out var failed));
        Assert.Equal(ReadingStatus.Failed, failed.Status);

        source.Next = () => 7.0;
        _time.Advance(TimeSpan.FromSeconds(2));
        await scheduler.TickAsync();
        Assert.True(_store.TryGetLatest(Cpu, out var recovered));
        Assert.Equal(MetricReading<double>.Ok(7.0, Start.AddSeconds(2)), recovered);
    }
}
