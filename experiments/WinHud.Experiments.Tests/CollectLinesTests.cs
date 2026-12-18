using WinHud.Core.Metrics;
using WinHud.Experiments.CollectProbe;

namespace WinHud.Experiments.Tests;

public class CollectLinesTests
{
    private const ulong GiB = 1024UL * 1024 * 1024;
    private const long DiskGiB = 1024L * 1024 * 1024;

    private static readonly CollectValues Sample = new(
        12.34,
        new[] { 10.0, 20.0 },
        new MemoryUsage(32 * GiB, 8 * GiB),
        new GpuUsage("Test Card", 7.0, 2 * GiB, 12 * GiB),
        new[] { new DiskUsage("C:", 100 * DiskGiB, 25 * DiskGiB) },
        new NetworkState(true, "Ethernet", "10.9.8.7", 2048, 512),
        4.0,
        new[] { new ProcessUsage(1, "SECRET-PROCESS", 3.2) },
        new ActiveWindow("SECRET-TITLE", "SECRET-APP"),
        new MediaInfo("SECRET-SONG", "SECRET-ARTIST", true));

    private static string Text(IReadOnlyList<KeyValuePair<string, string>> lines) =>
        string.Join("\n", lines.Select(line => line.Key + ": " + line.Value));

    [Fact]
    public void Public_lines_never_contain_private_text()
    {
        var text = Text(CollectLines.Public(Sample));

        Assert.DoesNotContain("SECRET", text);
        Assert.DoesNotContain("10.9.8.7", text);
    }

    [Fact]
    public void Private_lines_show_what_the_public_lines_hide()
    {
        var text = Text(CollectLines.Private(Sample));

        Assert.Contains("10.9.8.7", text);
        Assert.Contains("SECRET-PROCESS 3.2", text);
        Assert.Contains("SECRET-APP | SECRET-TITLE", text);
        Assert.Contains("SECRET-SONG | SECRET-ARTIST", text);
    }

    [Fact]
    public void Public_lines_show_sizes_counts_and_lengths()
    {
        var lines = CollectLines.Public(Sample).ToDictionary(line => line.Key, line => line.Value);

        Assert.Equal("12.3", lines["cpu.total"]);
        Assert.Equal("2 | 10.0 20.0", lines["cpu.cores"]);
        Assert.Equal("8.0 / 32.0 GiB", lines["memory"]);
        Assert.Equal("Test Card | 7.0 % | 2.0 / 12.0 GiB", lines["gpu"]);
        Assert.Equal("C: 75.0 / 100.0 GiB", lines["disks"]);
        Assert.Equal("connected | Ethernet | address set | down 2.0 KB/s | up 512 B/s", lines["network"]);
        Assert.Equal("4.0 ms", lines["ping"]);
        Assert.Equal("1 | 3.2", lines["processes"]);
        Assert.Equal("title 12 chars | process 10 chars", lines["activeWindow"]);
        Assert.Equal("playing | title 11 chars | artist 13 chars", lines["media"]);
    }

    [Fact]
    public void Missing_values_are_written_as_none()
    {
        Assert.All(CollectLines.Public(CollectValues.Empty), line => Assert.Equal("none", line.Value));
        Assert.All(CollectLines.Private(CollectValues.Empty), line => Assert.Equal("none", line.Value));
    }
}
