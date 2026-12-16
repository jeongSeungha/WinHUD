using WinHud.Core.Metrics;

namespace WinHud.Sources.Windows.Tests;

public class ProcessCpuTests
{
    private static readonly TimeSpan TwoSeconds = TimeSpan.FromSeconds(2);

    private static ProcessSample Sample(int id, string name, double cpuSeconds) =>
        new(id, name, TimeSpan.FromSeconds(cpuSeconds));

    [Fact]
    public void Usage_is_cpu_time_over_elapsed_time_and_processor_count()
    {
        var top = ProcessCpu.Top(new[] { Sample(1, "a", 10) }, new[] { Sample(1, "a", 12) }, TwoSeconds, 4);

        Assert.Equal(new ProcessUsage(1, "a", 25.0), Assert.Single(top));
    }

    [Fact]
    public void Only_the_five_busiest_are_kept_busiest_first()
    {
        var previous = Enumerable.Range(1, 7).Select(id => Sample(id, "p" + id, 0)).ToArray();
        var current = Enumerable.Range(1, 7).Select(id => Sample(id, "p" + id, id * 0.1)).ToArray();

        var top = ProcessCpu.Top(previous, current, TwoSeconds, 1);

        Assert.Equal(new[] { 7, 6, 5, 4, 3 }, top.Select(usage => usage.Id));
    }

    [Fact]
    public void A_process_that_was_not_there_before_is_left_out()
    {
        var top = ProcessCpu.Top(
            new[] { Sample(1, "old", 10) },
            new[] { Sample(1, "old", 11), Sample(2, "new", 5) },
            TwoSeconds,
            4);

        Assert.Equal(1, Assert.Single(top).Id);
    }

    [Fact]
    public void A_reused_process_id_is_left_out()
    {
        var top = ProcessCpu.Top(new[] { Sample(1, "old", 50) }, new[] { Sample(1, "new", 0.5) }, TwoSeconds, 4);

        Assert.Empty(top);
    }

    [Fact]
    public void Ties_are_ordered_by_name_then_id()
    {
        var samples = new[] { Sample(1, "b", 3), Sample(3, "a", 3), Sample(2, "a", 3) };

        var top = ProcessCpu.Top(samples, samples, TwoSeconds, 4);

        Assert.Equal(new[] { 2, 3, 1 }, top.Select(usage => usage.Id));
    }

    [Fact]
    public void No_elapsed_time_gives_an_empty_list()
    {
        var samples = new[] { Sample(1, "a", 3) };

        Assert.Empty(ProcessCpu.Top(samples, samples, TimeSpan.Zero, 4));
    }
}
