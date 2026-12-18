using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class PingSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_five_seconds()
    {
        using var source = new PingSource("127.0.0.1", new SnapshotStore(), TimeProvider.System);

        Assert.Equal("ping", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(5), source.Interval);
    }

    [Fact]
    public async Task This_machine_answers()
    {
        var store = new SnapshotStore();
        using var source = new PingSource("127.0.0.1", store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Ping, out var reading));
        Assert.True(reading.IsOk);
        Assert.True(reading.Value >= 0);
    }

    /// <summary>192.0.2.1은 문서 예시용으로 비워 둔 주소라 응답하는 곳이 없다.</summary>
    [Fact]
    public async Task An_address_that_does_not_answer_is_a_failure()
    {
        var store = new SnapshotStore();
        using var source = new PingSource("192.0.2.1", store, TimeProvider.System);

        var error = await Record.ExceptionAsync(() => source.PollAsync(CancellationToken.None));

        Assert.NotNull(error);
        Assert.False(store.TryGetLatest(MetricKeys.Ping, out _));
    }
}
