namespace WinHud.Experiments.Assistant.Tests;

public class ProbeReportTests
{
    [Fact]
    public void Lines_are_name_colon_value_with_invariant_numbers()
    {
        var report = new ProbeReport("assistant-test", new DateTimeOffset(2026, 12, 21, 9, 30, 0, TimeSpan.FromHours(9)));
        report.Add("seconds", 1.5, "0.0");
        report.Add("verdict", "PASS");

        Assert.Equal(
            "experiment: assistant-test\ntime: 2026-12-21T09:30:00+09:00\nseconds: 1.5\nverdict: PASS\n",
            report.ToText());
    }
}
