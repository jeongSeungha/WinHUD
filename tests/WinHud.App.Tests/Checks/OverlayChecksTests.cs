using WinHud.App.Checks;
using WinHud.App.Shell;

namespace WinHud.App.Tests.Checks;

public class OverlayChecksTests
{
    private static readonly string[] Overlay = { "cpu.total", "memory", "gpu", "network", "activeWindow" };

    private static readonly string[] None = Array.Empty<string>();

    // 창이 설계대로이고, 보이는 항목만 읽고, 값이 다 있고, CPU를 조금 쓴다.
    private static OverlayObservation Good => new(
        Looks: 61,
        VisibleLooks: 61,
        MissingStyles: 0,
        MisplacedLooks: 0,
        OutsideLooks: 0,
        Subscribed: Overlay,
        ExpectedSubscribed: Overlay,
        UnexpectedReadings: None,
        MissingValues: None,
        CpuPercent: 0.4);

    private static IReadOnlyList<string> Problems(OverlayObservation seen, bool smoke = false) =>
        OverlayChecks.Problems(seen, smoke);

    [Fact]
    public void A_window_that_behaves_and_reads_only_what_it_shows_passes()
    {
        Assert.Empty(Problems(Good));
    }

    [Fact]
    public void The_cpu_limit_is_one_percent()
    {
        Assert.Equal(1.0, OverlayChecks.CpuLimitPercent);
    }

    [Fact]
    public void Four_styles_are_required()
    {
        Assert.Equal(
            User32.ExTransparent | User32.ExNoActivate | User32.ExToolWindow | User32.ExTopmost,
            OverlayChecks.RequiredStyles);
        Assert.Equal(4, OverlayChecks.Styles.Count);
        Assert.Equal(OverlayChecks.RequiredStyles, OverlayChecks.Styles.Aggregate(0L, (all, style) => all | style.Style));
    }

    [Fact]
    public void A_window_never_seen_fails_and_nothing_else_is_judged()
    {
        var seen = Good with
        {
            VisibleLooks = 0,
            MissingValues = new[] { "gpu" },
            CpuPercent = null,
        };

        Assert.Equal(new[] { "window: never visible" }, Problems(seen));
    }

    [Fact]
    public void A_window_hidden_for_part_of_the_time_fails()
    {
        Assert.Equal(new[] { "window: hidden in 3 of 61 looks" }, Problems(Good with { VisibleLooks = 58 }));
    }

    [Theory]
    [InlineData(User32.ExTransparent, "window: click-through is not set")]
    [InlineData(User32.ExNoActivate, "window: no-activate is not set")]
    [InlineData(User32.ExToolWindow, "window: tool-window is not set")]
    [InlineData(User32.ExTopmost, "window: topmost is not set")]
    public void Each_missing_style_is_reported(long style, string problem)
    {
        Assert.Equal(new[] { problem }, Problems(Good with { MissingStyles = style }));
    }

    [Fact]
    public void Several_missing_styles_are_all_reported()
    {
        var problems = Problems(Good with { MissingStyles = OverlayChecks.RequiredStyles });

        Assert.Equal(4, problems.Count);
    }

    [Fact]
    public void A_window_away_from_the_computed_position_fails()
    {
        Assert.Equal(
            new[] { "window: not at the computed position in 2 looks" },
            Problems(Good with { MisplacedLooks = 2 }));
    }

    [Fact]
    public void A_window_outside_the_work_area_fails()
    {
        Assert.Equal(
            new[] { "window: outside the work area in 1 looks" },
            Problems(Good with { OutsideLooks = 1 }));
    }

    [Fact]
    public void The_order_of_the_sources_does_not_matter()
    {
        Assert.Empty(Problems(Good with { Subscribed = new[] { "activeWindow", "network", "gpu", "memory", "cpu.total" } }));
    }

    [Fact]
    public void Reading_more_than_the_overlay_shows_fails()
    {
        var seen = Good with { Subscribed = Overlay.Append("ping").ToArray() };

        Assert.Equal(
            new[] { "sources: reading [cpu.total, memory, gpu, network, activeWindow, ping] instead of [cpu.total, memory, gpu, network, activeWindow]" },
            Problems(seen));
    }

    [Fact]
    public void Reading_less_than_the_overlay_shows_fails()
    {
        var seen = Good with { Subscribed = new[] { "cpu.total", "memory" } };

        Assert.Equal(
            new[] { "sources: reading [cpu.total, memory] instead of [cpu.total, memory, gpu, network, activeWindow]" },
            Problems(seen));
    }

    [Fact]
    public void Reading_nothing_fails()
    {
        Assert.Equal(
            new[] { "sources: reading [] instead of [cpu.total, memory, gpu, network, activeWindow]" },
            Problems(Good with { Subscribed = None }));
    }

    [Fact]
    public void With_a_calendar_address_the_agenda_is_read_too()
    {
        var withAgenda = Overlay.Append("agenda").ToArray();

        Assert.Empty(Problems(Good with { Subscribed = withAgenda, ExpectedSubscribed = withAgenda }));
        Assert.Single(Problems(Good with { ExpectedSubscribed = withAgenda }));
    }

    [Fact]
    public void A_value_the_overlay_does_not_show_must_not_have_been_read()
    {
        var seen = Good with { UnexpectedReadings = new[] { "processes", "media" } };

        Assert.Equal(new[] { "sources: read values the overlay does not show [processes, media]" }, Problems(seen));
    }

    [Fact]
    public void Each_missing_value_is_reported()
    {
        var seen = Good with { MissingValues = new[] { "gpu", "cpu temperature" } };

        Assert.Equal(new[] { "values: no gpu", "values: no cpu temperature" }, Problems(seen));
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.99, true)]
    [InlineData(1.0, false)]
    [InlineData(2.5, false)]
    public void The_app_and_the_helper_together_must_stay_under_one_percent(double percent, bool passes)
    {
        var problems = Problems(Good with { CpuPercent = percent });

        if (passes)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Equal(new[] { "cpu: the app and the helper together use 1% or more" }, problems);
        }
    }

    [Fact]
    public void Cpu_use_that_could_not_be_measured_fails()
    {
        Assert.Equal(new[] { "cpu: could not be measured" }, Problems(Good with { CpuPercent = null }));
    }

    [Fact]
    public void The_build_machine_is_not_judged_on_values_or_cpu()
    {
        var seen = Good with
        {
            MissingValues = new[] { "gpu", "cpu temperature", "gpu temperature" },
            CpuPercent = null,
        };

        Assert.Empty(Problems(seen, smoke: true));
        Assert.Empty(Problems(Good with { CpuPercent = 30 }, smoke: true));
    }

    [Fact]
    public void The_build_machine_is_still_judged_on_the_window_and_the_sources()
    {
        var seen = Good with
        {
            MissingStyles = User32.ExTransparent,
            MisplacedLooks = 1,
            Subscribed = None,
            UnexpectedReadings = new[] { "disks" },
        };

        Assert.Equal(4, Problems(seen, smoke: true).Count);
    }
}
