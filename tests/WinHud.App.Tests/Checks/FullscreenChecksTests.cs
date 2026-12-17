using WinHud.App.Checks;
using WinHud.App.Pipeline;
using WinHud.Core.Display;

namespace WinHud.App.Tests.Checks;

public class FullscreenChecksTests
{
    private static readonly string[] Overlay = { "cpu.total", "memory", "gpu", "network", "activeWindow" };

    private static readonly string[] Full =
    {
        "cpu.total", "memory", "gpu", "network", "activeWindow", "cpu.cores", "disks", "ping", "processes", "media",
    };

    private static readonly string[] None = Array.Empty<string>();

    // 창이 주 모니터를 덮고, 열려 있는 동안 오버레이가 숨고, 전체 화면의 항목을 읽고, 닫자마자 되돌아오고, 프레임이 목표에 맞는다.
    private static FullscreenObservation Good => new(
        Opened: true,
        ClosedEarly: false,
        OpenLooks: 31,
        MisplacedLooks: 0,
        NotTopmostLooks: 0,
        BecameForeground: true,
        OverlayShownLooks: 0,
        WrongSourceLooks: 0,
        Subscribed: Full,
        ExpectedSubscribed: Full,
        OverlayBackSeconds: 0.0,
        SourcesBackSeconds: 0.0,
        MissingValues: None,
        Frames: Frames(),
        HotkeyRegistered: true);

    private static FrameSummary Frames(double average = 59.9, double slowPercent = 0.2, int target = 60, int frames = 1600) =>
        new(target, frames, 27.0, average, 21.0, slowPercent);

    private static IReadOnlyList<string> Problems(FullscreenObservation seen, bool smoke = false) =>
        FullscreenChecks.Problems(seen, smoke);

    [Fact]
    public void A_hud_that_opens_reads_everything_and_closes_cleanly_passes()
    {
        Assert.Empty(Problems(Good));
        Assert.Empty(Problems(Good, smoke: true));
    }

    [Fact]
    public void The_overlay_and_the_sources_have_three_seconds_to_come_back()
    {
        Assert.Equal(TimeSpan.FromSeconds(3), FullscreenChecks.RestoreLimit);
    }

    [Fact]
    public void A_hud_that_never_opened_fails_and_nothing_else_is_judged()
    {
        var seen = Good with
        {
            Opened = false,
            OpenLooks = 0,
            OverlayBackSeconds = null,
            SourcesBackSeconds = null,
            MissingValues = new[] { "ping" },
            Frames = Frames(frames: 0),
            HotkeyRegistered = false,
        };

        Assert.Equal(new[] { "fullscreen: did not open" }, Problems(seen));
        Assert.Equal(new[] { "fullscreen: did not open" }, Problems(seen, smoke: true));
    }

    [Fact]
    public void Closing_before_the_time_is_up_fails_on_a_real_desktop()
    {
        var seen = Good with { ClosedEarly = true };

        Assert.Equal(new[] { "fullscreen: closed before the time was up" }, Problems(seen));
        Assert.Empty(Problems(seen, smoke: true));
    }

    [Fact]
    public void The_window_must_cover_the_primary_monitor_every_time()
    {
        var seen = Good with { MisplacedLooks = 2 };

        Assert.Equal(new[] { "window: not the primary monitor's rectangle in 2 looks" }, Problems(seen));
        Assert.Equal(new[] { "window: not the primary monitor's rectangle in 2 looks" }, Problems(seen, smoke: true));
    }

    [Fact]
    public void A_window_covers_the_monitor_only_with_the_same_four_edges()
    {
        var monitor = new PixelRect(0, 0, 2560, 1440);

        Assert.True(new FullscreenWindowLook(true, monitor, monitor, true, true).CoversMonitor);
        Assert.False(new FullscreenWindowLook(true, new PixelRect(0, 0, 2560, 1400), monitor, true, true).CoversMonitor);
        Assert.False(new FullscreenWindowLook(true, new PixelRect(-1, 0, 2560, 1440), monitor, true, true).CoversMonitor);
        Assert.False(new FullscreenWindowLook(true, new PixelRect(0, 0, 2561, 1441), monitor, true, true).CoversMonitor);
    }

    [Fact]
    public void The_overlay_must_stay_hidden_while_the_hud_is_open()
    {
        var seen = Good with { OverlayShownLooks = 3 };

        Assert.Equal(new[] { "overlay: shown in 3 looks while the full-screen HUD was open" }, Problems(seen));
        Assert.Equal(new[] { "overlay: shown in 3 looks while the full-screen HUD was open" }, Problems(seen, smoke: true));
    }

    [Fact]
    public void The_overlay_must_come_back_after_closing()
    {
        var seen = Good with { OverlayBackSeconds = null };

        Assert.Equal(new[] { "overlay: not back within 3 seconds of closing" }, Problems(seen));
        Assert.Equal(new[] { "overlay: not back within 3 seconds of closing" }, Problems(seen, smoke: true));
        Assert.Empty(Problems(Good with { OverlayBackSeconds = 3.0 }));
    }

    [Fact]
    public void The_full_set_must_be_read_while_the_hud_is_open()
    {
        var seen = Good with { WrongSourceLooks = 4, Subscribed = Overlay };
        var expected = new[]
        {
            "sources: reading [cpu.total, memory, gpu, network, activeWindow] instead of "
            + "[cpu.total, memory, gpu, network, activeWindow, cpu.cores, disks, ping, processes, media] in 4 looks",
        };

        Assert.Equal(expected, Problems(seen));
        Assert.Equal(expected, Problems(seen, smoke: true));
    }

    [Fact]
    public void The_sources_must_go_back_to_the_overlays_after_closing()
    {
        var seen = Good with { SourcesBackSeconds = null };

        Assert.Equal(new[] { "sources: not back to the overlay's within 3 seconds of closing" }, Problems(seen));
        Assert.Equal(new[] { "sources: not back to the overlay's within 3 seconds of closing" }, Problems(seen, smoke: true));
        Assert.Empty(Problems(Good with { SourcesBackSeconds = 3.0 }));
    }

    [Fact]
    public void Topmost_and_the_foreground_are_judged_only_on_a_real_desktop()
    {
        var seen = Good with { NotTopmostLooks = 1, BecameForeground = false };

        Assert.Equal(
            new[] { "window: topmost is not set", "window: never became the foreground window" },
            Problems(seen));
        Assert.Empty(Problems(seen, smoke: true));
    }

    [Fact]
    public void Every_missing_value_is_named()
    {
        var seen = Good with { MissingValues = new[] { "cpu cores", "fan speed" } };

        Assert.Equal(new[] { "values: no cpu cores", "values: no fan speed" }, Problems(seen));
        Assert.Empty(Problems(seen, smoke: true));
    }

    [Theory]
    [InlineData(60, 58.0, true)]
    [InlineData(60, 57.99, false)]
    [InlineData(30, 28.0, true)]
    [InlineData(30, 27.9, false)]
    public void The_average_may_be_two_below_the_target(int target, double average, bool passes)
    {
        var problems = Problems(Good with { Frames = Frames(average, target: target) });

        Assert.Equal(passes ? None : new[] { $"frames: the average is below {target - 2} fps" }, problems);
    }

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.01, false)]
    public void One_percent_of_the_frames_may_be_slow(double slowPercent, bool passes)
    {
        var problems = Problems(Good with { Frames = Frames(slowPercent: slowPercent) });

        Assert.Equal(passes ? None : new[] { "frames: more than 1% took longer than 25 ms" }, problems);
    }

    [Fact]
    public void The_slow_limit_follows_the_target()
    {
        var problems = Problems(Good with { Frames = Frames(29.5, slowPercent: 4, target: 30) });

        Assert.Equal(new[] { "frames: more than 1% took longer than 50 ms" }, problems);
    }

    [Fact]
    public void Frames_that_were_not_measured_fail()
    {
        var problems = Problems(Good with { Frames = new FrameSummary(60, 1, 0, 0, 0, 0) });

        Assert.Equal(new[] { "frames: not measured" }, problems);
    }

    [Fact]
    public void The_hotkey_must_be_registered()
    {
        var seen = Good with { HotkeyRegistered = false };

        Assert.Equal(new[] { "hotkey: not registered" }, Problems(seen));
        Assert.Empty(Problems(seen, smoke: true));
    }

    [Fact]
    public void The_smoke_run_judges_only_the_window_size_the_overlay_and_the_sources()
    {
        var seen = Good with
        {
            ClosedEarly = true,
            NotTopmostLooks = 5,
            BecameForeground = false,
            MissingValues = new[] { "cpu cores", "disks", "ping", "processes", "fan speed" },
            Frames = Frames(12.0, slowPercent: 60),
            HotkeyRegistered = false,
        };

        Assert.Empty(Problems(seen, smoke: true));
        Assert.Equal(11, Problems(seen).Count);
    }

    [Fact]
    public void Problems_come_in_the_order_of_the_table()
    {
        var seen = Good with
        {
            ClosedEarly = true,
            MisplacedLooks = 1,
            OverlayShownLooks = 1,
            OverlayBackSeconds = null,
            WrongSourceLooks = 1,
            SourcesBackSeconds = null,
            HotkeyRegistered = false,
        };

        Assert.Equal(
            new[] { "fullscreen", "window", "overlay", "overlay", "sources", "sources", "hotkey" },
            Problems(seen).Select(problem => problem[..problem.IndexOf(':')]));
    }

    [Fact]
    public void While_open_everything_the_hud_can_show_is_expected()
    {
        Assert.Equal(
            HudPipeline.SourcesFor(CollectMode.Full),
            FullscreenChecks.Expected(CollectMode.Full, agendaConfigured: true, weatherConfigured: true));
    }

    [Fact]
    public void The_agenda_and_the_weather_are_expected_only_when_they_are_set_up()
    {
        var bare = FullscreenChecks.Expected(CollectMode.Full, agendaConfigured: false, weatherConfigured: false);

        Assert.Equal(Full, bare);
        Assert.Equal(Full.Append("weather"), FullscreenChecks.Expected(CollectMode.Full, false, true));
        Assert.Contains("agenda", FullscreenChecks.Expected(CollectMode.Full, true, false));
        Assert.DoesNotContain("weather", FullscreenChecks.Expected(CollectMode.Full, true, false));
    }

    [Fact]
    public void After_closing_the_overlays_sources_are_expected()
    {
        Assert.Equal(Overlay, FullscreenChecks.Expected(CollectMode.Overlay, agendaConfigured: false, weatherConfigured: true));
        Assert.Equal(Overlay.Append("agenda"), FullscreenChecks.Expected(CollectMode.Overlay, agendaConfigured: true, weatherConfigured: true));
        Assert.Empty(FullscreenChecks.Expected(CollectMode.Idle, agendaConfigured: true, weatherConfigured: true));
    }
}
