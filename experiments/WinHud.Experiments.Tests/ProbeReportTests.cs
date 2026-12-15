using System.Globalization;
using System.Text;

namespace WinHud.Experiments.Tests;

public class ProbeReportTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 15, 21, 3, 11, TimeSpan.FromHours(9));

    [Fact]
    public void Report_starts_with_the_experiment_and_time()
    {
        var report = new ProbeReport("render", Time);
        report.Add("verdict", "PASS");

        Assert.Equal("experiment: render\ntime: 2026-12-15T21:03:11+09:00\nverdict: PASS\n", report.ToText());
    }

    [Fact]
    public void Numbers_use_a_decimal_point_in_any_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var report = new ProbeReport("render", Time);
            report.Add("averageFps", 59.94);
            report.Add("frames", 1200.0, "0");

            Assert.EndsWith("averageFps: 59.94\nframes: 1200\n", report.ToText());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Save_creates_the_folder_and_writes_utf8_without_a_byte_order_mark()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"winhud-probe-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, "results", "render.txt");
        try
        {
            var report = new ProbeReport("render", Time);
            report.Add("note", "한글");
            report.Save(path);

            var bytes = File.ReadAllBytes(path);
            Assert.Equal((byte)'e', bytes[0]);
            Assert.Equal(report.ToText(), Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
