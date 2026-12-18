using Microsoft.Extensions.Time.Testing;
using WinHud.App.Settings;

namespace WinHud.App.Tests.Settings;

public sealed class SettingsWatcherTests : IDisposable
{
    private readonly TempFolder _folder = new("watch");
    private readonly FakeTimeProvider _time = new();
    private readonly string _directory;
    private readonly string _path;
    private int _changes;

    public SettingsWatcherTests()
    {
        _directory = _folder.File("WinHUD");
        _path = Path.Combine(_directory, "settings.json");
    }

    public void Dispose() => _folder.Dispose();

    private int Changes => Volatile.Read(ref _changes);

    private SettingsWatcher NewWatcher() => new(_path, _time, () => Interlocked.Increment(ref _changes));

    // 파일 변경 알림은 다른 스레드에서 조금 늦게 온다. 올 때까지 시계를 밀어 본다. 10초 안에 오지 않으면 실패다.
    private bool WaitForChange()
    {
        for (var attempt = 0; attempt < 500 && Changes == 0; attempt++)
        {
            Thread.Sleep(20);
            _time.Advance(SettingsWatcher.Debounce);
        }

        return Changes > 0;
    }

    [Fact]
    public void The_wait_after_the_last_change_is_half_a_second()
    {
        Assert.Equal(TimeSpan.FromSeconds(0.5), SettingsWatcher.Debounce);
    }

    [Fact]
    public void The_folder_is_created_so_that_a_file_made_later_is_seen()
    {
        using var watcher = NewWatcher();

        Assert.True(Directory.Exists(_directory));
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public void A_change_is_reported_half_a_second_after_it()
    {
        using var watcher = NewWatcher();

        watcher.Touch();
        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Equal(0, Changes);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, Changes);
    }

    [Fact]
    public void Changes_close_together_are_reported_once()
    {
        using var watcher = NewWatcher();

        watcher.Touch();
        _time.Advance(TimeSpan.FromMilliseconds(400));
        watcher.Touch();
        _time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(0, Changes);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(1, Changes);

        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(1, Changes);
    }

    [Fact]
    public void A_new_file_is_seen()
    {
        using var watcher = NewWatcher();

        File.WriteAllText(_path, "{}");

        Assert.True(WaitForChange());
    }

    [Fact]
    public void Saving_over_the_file_is_seen()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, "{}");
        using var watcher = NewWatcher();

        File.WriteAllText(_path, """{ "hotkey": "Ctrl+Alt+J" }""");

        Assert.True(WaitForChange());
    }

    [Fact]
    public void Replacing_the_file_the_way_some_editors_save_is_seen()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, "{}");
        using var watcher = NewWatcher();

        var temporary = Path.Combine(_directory, "settings.json.tmp");
        File.WriteAllText(temporary, """{ "hotkey": "Ctrl+Alt+J" }""");
        File.Move(temporary, _path, overwrite: true);

        Assert.True(WaitForChange());
    }

    [Fact]
    public void Deleting_the_file_is_seen()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_path, "{}");
        using var watcher = NewWatcher();

        File.Delete(_path);

        Assert.True(WaitForChange());
    }

    [Fact]
    public void Other_files_in_the_folder_are_ignored()
    {
        using var watcher = NewWatcher();

        File.WriteAllText(Path.Combine(_directory, "secrets.dat"), "secret");
        Thread.Sleep(300);
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, Changes);
    }

    [Fact]
    public void Nothing_is_reported_after_it_is_closed()
    {
        var watcher = NewWatcher();
        watcher.Touch();

        watcher.Dispose();
        watcher.Touch();
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, Changes);
    }
}
