using System.Text;
using WinHud.App.Checks;

namespace WinHud.App.Tests.Checks;

public class CheckReportTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 16, 21, 3, 11, TimeSpan.FromHours(9));

    [Fact]
    public void It_starts_with_the_name_and_the_time()
    {
        var report = new CheckReport("overlay", Time);

        Assert.Equal("experiment: overlay\ntime: 2026-12-16T21:03:11+09:00\n", report.ToText());
    }

    [Fact]
    public void Lines_keep_their_order_and_the_same_name_can_repeat()
    {
        var report = new CheckReport("overlay", Time);

        report.Add("problem", "first");
        report.Add("problem", "second");
        report.Add("verdict", "FAIL");

        Assert.EndsWith("problem: first\nproblem: second\nverdict: FAIL\n", report.ToText());
    }

    [Fact]
    public void Values_are_written_the_same_way_on_every_pc()
    {
        var report = new CheckReport("overlay", Time);

        report.Add("smoke", true);
        report.Add("remoteSession", false);
        report.Add("looks", 61);
        report.Add("cpu.totalPercent", 0.456, "0.00");
        report.Add("window.scale", 1.25, "0.00");
        report.Add("cpu.helperPercent", null, "0.00");

        Assert.EndsWith(
            "smoke: yes\nremoteSession: no\nlooks: 61\ncpu.totalPercent: 0.46\nwindow.scale: 1.25\ncpu.helperPercent: none\n",
            report.ToText());
    }

    [Fact]
    public void Saving_makes_the_folder_and_writes_utf8_without_a_mark()
    {
        using var folder = new TempFolder("report");
        var path = folder.File("results", "overlay.txt");
        var report = new CheckReport("overlay", Time);
        report.Add("verdict", "PASS");

        report.Save(path);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal(report.ToText(), Encoding.UTF8.GetString(bytes));
        Assert.Equal((byte)'e', bytes[0]);
    }

    [Fact]
    public void Saving_again_replaces_the_file()
    {
        using var folder = new TempFolder("report");
        var path = folder.File("overlay.txt");
        var first = new CheckReport("overlay", Time);
        first.Add("verdict", "FAIL");
        first.Save(path);
        var second = new CheckReport("overlay", Time);
        second.Add("verdict", "PASS");

        second.Save(path);

        Assert.Equal(second.ToText(), File.ReadAllText(path));
    }
}
