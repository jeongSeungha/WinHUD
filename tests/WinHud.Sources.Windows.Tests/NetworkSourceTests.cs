using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class NetworkSourceTests
{
    [Fact]
    public void Is_named_after_its_key_and_polls_every_second()
    {
        using var source = new NetworkSource(new SnapshotStore(), TimeProvider.System);

        Assert.Equal("network", source.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), source.Interval);
    }

    [Fact]
    public async Task Reports_a_state_with_plausible_values()
    {
        var store = new SnapshotStore();
        using var source = new NetworkSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);
        await Task.Delay(300);
        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.Network, out var reading));
        Assert.True(reading.IsOk);
        var network = reading.Value!;
        Assert.True(network.DownBytesPerSecond >= 0);
        Assert.True(network.UpBytesPerSecond >= 0);
        Assert.Equal(network.IsConnected, network.Address.Length > 0);
        Assert.Equal(network.IsConnected, network.InterfaceName.Length > 0);
    }
}
