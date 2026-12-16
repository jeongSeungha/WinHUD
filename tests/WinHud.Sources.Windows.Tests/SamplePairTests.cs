using Microsoft.Extensions.Time.Testing;

namespace WinHud.Sources.Windows.Tests;

public class SamplePairTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
    private int _reads;

    private SamplePair<int> Pair() => new(() => ++_reads, _time);

    /// <summary>처음 읽기처럼 짧게 기다리는 호출을 끝까지 돌린다.</summary>
    private async Task<(int Previous, int Current)> PrimedAsync(SamplePair<int> pair)
    {
        var pending = pair.NextAsync(CancellationToken.None);
        _time.Advance(SamplePair.PrimeDelay);
        return await pending;
    }

    [Fact]
    public async Task First_call_reads_twice_a_short_moment_apart()
    {
        var pair = Pair();

        var pending = pair.NextAsync(CancellationToken.None);

        Assert.Equal(1, _reads);
        Assert.False(pending.IsCompleted);

        _time.Advance(SamplePair.PrimeDelay);
        var (previous, current) = await pending;

        Assert.Equal(1, previous);
        Assert.Equal(2, current);
    }

    [Fact]
    public async Task Next_call_pairs_with_the_previous_reading()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(TimeSpan.FromSeconds(1));

        var (previous, current) = await pair.NextAsync(CancellationToken.None);

        Assert.Equal(2, previous);
        Assert.Equal(3, current);
        Assert.Equal(3, _reads);
    }

    [Fact]
    public async Task A_pause_at_the_limit_still_uses_the_previous_reading()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(SamplePair.MaxGap);

        var (previous, current) = await pair.NextAsync(CancellationToken.None);

        Assert.Equal(2, previous);
        Assert.Equal(3, current);
    }

    [Fact]
    public async Task After_a_long_pause_it_reads_twice_again()
    {
        var pair = Pair();
        await PrimedAsync(pair);
        _time.Advance(SamplePair.MaxGap + TimeSpan.FromSeconds(1));

        var (previous, current) = await PrimedAsync(pair);

        Assert.Equal(3, previous);
        Assert.Equal(4, current);
    }

    [Fact]
    public async Task Cancellation_during_the_short_wait_is_reported()
    {
        var pair = Pair();
        using var cancel = new CancellationTokenSource();

        var pending = pair.NextAsync(cancel.Token);
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }
}
