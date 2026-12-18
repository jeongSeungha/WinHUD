namespace WinHud.Core.Metrics;

/// <summary>
/// 구독자가 있는 수집기만 주기에 맞춰 읽는다. 수집기는 서로 독립해서 돌고,
/// 읽기에 실패하면 간격을 두 배씩 늘려 다시 시도한다.
/// </summary>
public sealed class PollScheduler
{
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan TickPeriod = TimeSpan.FromMilliseconds(250);

    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries;
    private readonly TimeProvider _time;

    public PollScheduler(IEnumerable<IMetricSource> sources, TimeProvider time)
    {
        _time = time;
        _entries = sources.ToDictionary(source => source.Name, source => new Entry(source));
    }

    /// <summary>수집기가 읽기에 실패했을 때 수집기 이름과 예외를 알린다. 로그용이다.</summary>
    public event Action<string, Exception>? PollFailed;

    public static TimeSpan RetryDelay(TimeSpan interval, int failures)
    {
        var ticks = interval.Ticks * Math.Pow(2, Math.Min(failures, 32));
        return ticks >= MaxRetryDelay.Ticks ? MaxRetryDelay : TimeSpan.FromTicks((long)ticks);
    }

    public IDisposable Subscribe(string sourceName)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(sourceName, out var entry))
            {
                throw new ArgumentException($"Unknown metric source '{sourceName}'.", nameof(sourceName));
            }

            if (entry.Subscribers == 0)
            {
                entry.NextDue = _time.GetUtcNow();
            }

            entry.Subscribers++;
            return new Subscription(this, entry);
        }
    }

    public Task TickAsync(CancellationToken cancellationToken = default)
    {
        var due = new List<Entry>();
        var now = _time.GetUtcNow();
        lock (_gate)
        {
            foreach (var entry in _entries.Values)
            {
                if (entry.Subscribers > 0 && !entry.Running && !entry.Unsupported && entry.NextDue <= now)
                {
                    entry.Running = true;
                    due.Add(entry);
                }
            }
        }

        var polls = new List<Task>(due.Count);
        foreach (var entry in due)
        {
            polls.Add(PollEntryAsync(entry, cancellationToken));
        }

        return Task.WhenAll(polls);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TickPeriod, _time);
        try
        {
            do
            {
                _ = TickAsync(cancellationToken);
            }
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task PollEntryAsync(Entry entry, CancellationToken cancellationToken)
    {
        var outcome = Outcome.Failed;
        Exception? failure = null;
        try
        {
            await entry.Source.PollAsync(cancellationToken).ConfigureAwait(false);
            outcome = Outcome.Ok;
        }
        catch (NotSupportedException)
        {
            outcome = Outcome.Unsupported;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = Outcome.Canceled;
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        try
        {
            if (outcome == Outcome.Failed)
            {
                entry.Source.PublishFailed();
                if (failure is not null)
                {
                    PollFailed?.Invoke(entry.Source.Name, failure);
                }
            }
            else if (outcome == Outcome.Unsupported)
            {
                entry.Source.PublishUnsupported();
            }
        }
        finally
        {
            Complete(entry, outcome);
        }
    }

    private void Complete(Entry entry, Outcome outcome)
    {
        var now = _time.GetUtcNow();
        lock (_gate)
        {
            entry.Running = false;
            switch (outcome)
            {
                case Outcome.Ok:
                    entry.Failures = 0;
                    entry.NextDue = now + entry.Source.Interval;
                    break;
                case Outcome.Failed:
                    entry.Failures++;
                    entry.NextDue = now + RetryDelay(entry.Source.Interval, entry.Failures);
                    break;
                case Outcome.Unsupported:
                    entry.Unsupported = true;
                    break;
                case Outcome.Canceled:
                    break;
            }
        }
    }

    private enum Outcome
    {
        Ok,
        Failed,
        Unsupported,
        Canceled,
    }

    private sealed class Entry
    {
        public Entry(IMetricSource source) => Source = source;

        public IMetricSource Source { get; }
        public int Subscribers { get; set; }
        public int Failures { get; set; }
        public DateTimeOffset NextDue { get; set; }
        public bool Running { get; set; }
        public bool Unsupported { get; set; }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly Entry _entry;
        private PollScheduler? _owner;

        public Subscription(PollScheduler owner, Entry entry)
        {
            _owner = owner;
            _entry = entry;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            if (owner is null)
            {
                return;
            }

            lock (owner._gate)
            {
                _entry.Subscribers--;
            }
        }
    }
}
