using Microsoft.Extensions.Time.Testing;
using WinHud.Core.Logging;

namespace WinHud.Core.Tests.Logging;

public sealed class FileLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"winhud-log-{Guid.NewGuid():N}");

    // 가짜 시계의 현지 시간대는 UTC다.
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 30, 5, TimeSpan.Zero));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }

        if (File.Exists(_directory))
        {
            File.Delete(_directory);
        }
    }

    private FileLog Log() => new(_directory, "test", _time);

    private string FileOf(string day) => Path.Combine(_directory, $"test-{day}.log");

    [Fact]
    public void Writes_a_timestamped_line_to_the_file_of_the_day()
    {
        Log().Write("started");

        Assert.Equal("2026-12-16 09:30:05 started" + Environment.NewLine, File.ReadAllText(FileOf("2026-12-16")));
    }

    [Fact]
    public void Appends_to_the_same_file_within_a_day()
    {
        var log = Log();

        log.Write("first");
        _time.Advance(TimeSpan.FromHours(1));
        log.Write("second");

        Assert.Equal(
            new[] { "2026-12-16 09:30:05 first", "2026-12-16 10:30:05 second" },
            File.ReadAllLines(FileOf("2026-12-16")));
    }

    [Fact]
    public void Starts_a_new_file_on_a_new_day()
    {
        var log = Log();

        log.Write("today");
        _time.Advance(TimeSpan.FromDays(1));
        log.Write("tomorrow");

        Assert.Equal(new[] { "2026-12-16 09:30:05 today" }, File.ReadAllLines(FileOf("2026-12-16")));
        Assert.Equal(new[] { "2026-12-17 09:30:05 tomorrow" }, File.ReadAllLines(FileOf("2026-12-17")));
    }

    [Fact]
    public void Removes_files_older_than_the_retention_period()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FileOf("2026-12-09"), "eighth day back");
        File.WriteAllText(FileOf("2026-12-10"), "seventh day, counting today");
        File.WriteAllText(FileOf("notes"), "not a dated log");
        File.WriteAllText(Path.Combine(_directory, "other-2026-01-01.log"), "another program's log");

        Log().Write("started");

        Assert.False(File.Exists(FileOf("2026-12-09")));
        Assert.True(File.Exists(FileOf("2026-12-10")));
        Assert.True(File.Exists(FileOf("2026-12-16")));
        Assert.True(File.Exists(FileOf("notes")));
        Assert.True(File.Exists(Path.Combine(_directory, "other-2026-01-01.log")));
    }

    [Fact]
    public void Line_breaks_in_a_message_are_flattened()
    {
        Log().Write("one\r\ntwo");

        Assert.Equal(new[] { "2026-12-16 09:30:05 one  two" }, File.ReadAllLines(FileOf("2026-12-16")));
    }

    [Fact]
    public void A_folder_that_cannot_be_created_is_ignored()
    {
        File.WriteAllText(_directory, "a file where the folder should be");

        Log().Write("started");

        Assert.True(File.Exists(_directory));
    }
}
