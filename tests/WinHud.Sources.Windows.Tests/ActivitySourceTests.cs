using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ActivitySourceTests
{
    private static readonly ActiveWindow Editor = new("notes.txt", "editor");
    private static readonly ActiveWindow Browser = new("Search", "browser");

    [Fact]
    public void Sources_are_named_after_their_keys()
    {
        var store = new SnapshotStore();
        var window = new ActiveWindowSource(store, TimeProvider.System);
        var media = new MediaSource(store, TimeProvider.System);

        Assert.Equal("activeWindow", window.Name);
        Assert.Equal(TimeSpan.FromSeconds(1), window.Interval);
        Assert.Equal("media", media.Name);
        Assert.Equal(TimeSpan.FromSeconds(2), media.Interval);
    }

    [Fact]
    public void Another_window_replaces_the_last_one()
    {
        Assert.Equal(Browser, ActiveWindowSource.Choose(Browser, isOwnWindow: false, last: Editor));
    }

    [Fact]
    public void The_huds_own_window_keeps_the_last_one()
    {
        Assert.Equal(Editor, ActiveWindowSource.Choose(null, isOwnWindow: true, last: Editor));
    }

    [Fact]
    public void No_window_at_all_is_reported_as_none()
    {
        Assert.Equal(ActiveWindow.None, ActiveWindowSource.Choose(null, isOwnWindow: false, last: Editor));
    }

    [Fact]
    public async Task Active_window_is_read_without_failing()
    {
        var store = new SnapshotStore();
        var source = new ActiveWindowSource(store, TimeProvider.System);

        await source.PollAsync(CancellationToken.None);

        Assert.True(store.TryGetLatest(MetricKeys.ActiveWindow, out var reading));
        Assert.True(reading.IsOk);
        Assert.NotNull(reading.Value!.Title);
        Assert.NotNull(reading.Value.ProcessName);
    }
}
