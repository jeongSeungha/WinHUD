using WinHud.Core.Display;

namespace WinHud.Core.Tests.Display;

public class FramePacingTests
{
    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromTicks((long)Math.Round(milliseconds * TimeSpan.TicksPerMillisecond));

    // 화면이 hz로 프레임의 차례를 알려 올 때 seconds 동안 그린 프레임의 시각.
    private static List<TimeSpan> Run(FramePacer pacer, double hz, double seconds, Func<int, double>? jitterMs = null)
    {
        var rendered = new List<TimeSpan>();
        var count = (int)(hz * seconds);
        for (var tick = 0; tick <= count; tick++)
        {
            var time = Ms((tick * 1000.0 / hz) + (jitterMs?.Invoke(tick) ?? 0));
            if (pacer.ShouldRender(time))
            {
                rendered.Add(time);
            }
        }

        return rendered;
    }

    private static double AverageFps(IReadOnlyList<TimeSpan> frames) =>
        (frames.Count - 1) / (frames[frames.Count - 1] - frames[0]).TotalSeconds;

    private static double LongestMs(IReadOnlyList<TimeSpan> frames) =>
        Enumerable.Range(1, frames.Count - 1).Max(index => (frames[index] - frames[index - 1]).TotalMilliseconds);

    [Fact]
    public void The_first_turn_is_drawn()
    {
        var pacer = new FramePacer(60);

        Assert.True(pacer.ShouldRender(Ms(1234)));
        Assert.Equal(60, pacer.MaxFps);
        Assert.Equal(16.6666, pacer.Interval.TotalMilliseconds, 3);
    }

    [Fact]
    public void Turns_before_the_next_frame_is_due_are_skipped()
    {
        var pacer = new FramePacer(60);
        pacer.ShouldRender(Ms(0));

        Assert.False(pacer.ShouldRender(Ms(4.2)));
        Assert.False(pacer.ShouldRender(Ms(8.3)));
        Assert.True(pacer.ShouldRender(Ms(16.7)));
        Assert.False(pacer.ShouldRender(Ms(20.8)));
    }

    [Fact]
    public void The_same_turn_reported_twice_is_drawn_once()
    {
        var pacer = new FramePacer(60);

        Assert.True(pacer.ShouldRender(Ms(100)));
        Assert.False(pacer.ShouldRender(Ms(100)));
    }

    [Theory]
    [InlineData(60, 240.0, 60.0)]
    [InlineData(60, 144.0, 60.0)]
    [InlineData(60, 120.0, 60.0)]
    [InlineData(60, 117.0, 60.0)]
    [InlineData(60, 119.88, 60.0)]
    [InlineData(30, 60.0, 30.0)]
    [InlineData(120, 240.0, 120.0)]
    [InlineData(15, 240.0, 15.0)]
    [InlineData(100, 240.0, 100.0)]
    public void The_average_matches_the_cap_on_a_faster_screen(int cap, double screenHz, double expected)
    {
        var frames = Run(new FramePacer(cap), screenHz, seconds: 20);

        Assert.Equal(expected, AverageFps(frames), 0);
        Assert.InRange(AverageFps(frames), expected - 0.5, expected + 0.5);
    }

    [Theory]
    [InlineData(60, 60.0)]
    [InlineData(60, 59.94)]
    [InlineData(240, 60.0)]
    [InlineData(240, 144.0)]
    [InlineData(120, 117.0)]
    public void A_screen_no_faster_than_the_cap_draws_every_turn(int cap, double screenHz)
    {
        var frames = Run(new FramePacer(cap), screenHz, seconds: 20);

        Assert.Equal((int)(screenHz * 20) + 1, frames.Count);
    }

    [Fact]
    public void Turns_that_come_a_little_early_or_late_are_still_drawn()
    {
        // 상한과 주사율이 같을 때 차례가 1ms씩 흔들려도 건너뛰지 않는다.
        var frames = Run(new FramePacer(60), 60, seconds: 20, jitterMs: tick => tick % 2 == 0 ? -1 : 1);

        Assert.Equal(1201, frames.Count);
    }

    [Fact]
    public void A_screen_slightly_faster_than_the_cap_drops_a_turn_now_and_then()
    {
        var frames = Run(new FramePacer(60), 60.5, seconds: 20);

        Assert.InRange(AverageFps(frames), 59.5, 60.5);
        Assert.InRange(LongestMs(frames), 16, 34);
    }

    [Fact]
    public void No_frame_is_slow_when_the_screen_is_twice_the_cap()
    {
        var frames = Run(new FramePacer(60), 117, seconds: 20);

        Assert.True(LongestMs(frames) < FrameStats.SlowIntervalMs(60));
    }

    [Fact]
    public void After_a_stall_the_missed_frames_are_not_made_up()
    {
        var pacer = new FramePacer(60);
        Run(pacer, 240, seconds: 1);

        // 1초부터 3초까지 화면이 멈췄다.
        var after = new List<TimeSpan>();
        for (var tick = 0; tick < 240; tick++)
        {
            var time = Ms(3000 + (tick * 1000.0 / 240));
            if (pacer.ShouldRender(time))
            {
                after.Add(time);
            }
        }

        Assert.InRange(after.Count, 59, 61);
        Assert.True(Enumerable.Range(1, after.Count - 1).All(index => (after[index] - after[index - 1]).TotalMilliseconds > 12));
    }

    [Fact]
    public void After_a_reset_the_next_turn_is_drawn()
    {
        var pacer = new FramePacer(60);
        pacer.ShouldRender(Ms(0));
        Assert.False(pacer.ShouldRender(Ms(1)));

        pacer.Reset();

        Assert.True(pacer.ShouldRender(Ms(2)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_cap_below_one_is_one(int cap)
    {
        Assert.Equal(1, new FramePacer(cap).MaxFps);
    }

    [Fact]
    public void Without_a_cap_every_turn_is_drawn()
    {
        // 차례가 고르지 않게 와도 하나도 건너뛰지 않는다(06 문서 13절).
        var pacer = new FramePacer(null);
        var frames = Run(pacer, 240, seconds: 20, jitterMs: tick => tick % 3 == 0 ? 1.5 : 0);

        Assert.Null(pacer.MaxFps);
        Assert.Equal(TimeSpan.Zero, pacer.Interval);
        Assert.Equal(4801, frames.Count);
    }

    [Fact]
    public void Without_a_cap_the_same_turn_reported_twice_is_drawn_once()
    {
        var pacer = new FramePacer(null);

        Assert.True(pacer.ShouldRender(Ms(100)));
        Assert.False(pacer.ShouldRender(Ms(100)));
        Assert.False(pacer.ShouldRender(Ms(99)));
        Assert.True(pacer.ShouldRender(Ms(100.1)));
    }

    [Fact]
    public void Without_a_cap_the_first_turn_after_a_reset_is_drawn()
    {
        var pacer = new FramePacer(null);
        pacer.ShouldRender(Ms(100));

        pacer.Reset();

        Assert.True(pacer.ShouldRender(Ms(50)));
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(240, 60)]
    [InlineData(30, 30)]
    [InlineData(15, 15)]
    [InlineData(null, 60)]
    public void The_goal_is_sixty_or_the_cap_if_that_is_lower(int? cap, int expected)
    {
        Assert.Equal(expected, FrameStats.TargetFor(cap));
    }

    [Fact]
    public void A_slow_frame_is_one_and_a_half_intervals_long()
    {
        Assert.Equal(25.0, FrameStats.SlowIntervalMs(60), 9);
        Assert.Equal(50.0, FrameStats.SlowIntervalMs(30), 9);
    }

    [Fact]
    public void The_first_three_seconds_are_left_out()
    {
        var stats = new FrameStats(60);
        for (var frame = 0; frame <= 600; frame++)
        {
            // 처음 3초는 초당 10프레임, 그 뒤로는 초당 100프레임.
            stats.Add(frame < 30 ? Ms(frame * 100) : Ms(3000 + ((frame - 30) * 10)));
        }

        var summary = stats.Summarize();

        Assert.Equal(571, summary.Frames);
        Assert.Equal(5.7, summary.Seconds, 6);
        Assert.Equal(100, summary.AverageFps, 6);
        Assert.Equal(10, summary.MaxIntervalMs, 6);
        Assert.Equal(0, summary.SlowFramePercent);
        Assert.True(summary.Passes);
    }

    [Fact]
    public void A_steady_sixty_frames_passes()
    {
        var stats = new FrameStats(60);
        foreach (var time in Run(new FramePacer(60), 240, seconds: 30))
        {
            stats.Add(time);
        }

        var summary = stats.Summarize();

        Assert.Equal(60, summary.TargetFps);
        Assert.InRange(summary.AverageFps, 59.5, 60.5);
        Assert.Equal(0, summary.SlowFramePercent);
        Assert.True(summary.Passes);
    }

    [Fact]
    public void An_average_more_than_two_below_the_goal_fails()
    {
        var stats = new FrameStats(60);
        for (var frame = 0; frame < 1000; frame++)
        {
            stats.Add(Ms(frame * 1000.0 / 57));
        }

        var summary = stats.Summarize();

        Assert.Equal(57, summary.AverageFps, 1);
        Assert.Equal(0, summary.SlowFramePercent);
        Assert.False(summary.Passes);
    }

    [Fact]
    public void Too_many_slow_frames_fail_even_with_a_good_average()
    {
        var stats = new FrameStats(60);
        var time = 0.0;
        for (var frame = 0; frame < 2000; frame++)
        {
            // 50프레임마다 한 번(2%) 30ms가 걸리고 나머지는 12ms다.
            time += frame % 50 == 0 ? 30 : 12;
            stats.Add(Ms(time));
        }

        var summary = stats.Summarize();

        Assert.True(summary.AverageFps > 58);
        Assert.Equal(30, summary.MaxIntervalMs, 6);
        Assert.InRange(summary.SlowFramePercent, 1.5, 2.5);
        Assert.False(summary.Passes);
    }

    [Fact]
    public void One_slow_frame_in_a_hundred_still_passes()
    {
        var stats = new FrameStats(60);
        var time = 0.0;
        for (var frame = 0; frame < 2000; frame++)
        {
            time += frame % 200 == 0 ? 30 : 16;
            stats.Add(Ms(time));
        }

        var summary = stats.Summarize();

        Assert.InRange(summary.SlowFramePercent, 0.3, 1.0);
        Assert.True(summary.Passes);
    }

    [Fact]
    public void Fewer_than_two_frames_is_not_a_pass()
    {
        var none = new FrameStats(60).Summarize();
        var one = new FrameStats(60);
        one.Add(Ms(0));
        one.Add(Ms(3000));

        Assert.Equal(new FrameSummary(60, 0, 0, 0, 0, 0), none);
        Assert.False(none.Passes);
        Assert.Equal(1, one.Summarize().Frames);
        Assert.False(one.Summarize().Passes);
    }

    [Fact]
    public void The_same_time_twice_counts_once()
    {
        var stats = new FrameStats(60);
        stats.Add(Ms(0));
        stats.Add(Ms(3000));
        stats.Add(Ms(3000));
        stats.Add(Ms(3016));

        Assert.Equal(2, stats.Summarize().Frames);
    }

    [Fact]
    public void A_lower_goal_allows_longer_frames()
    {
        var stats = new FrameStats(FrameStats.TargetFor(30));
        for (var frame = 0; frame < 300; frame++)
        {
            stats.Add(Ms(frame * 1000.0 / 30));
        }

        var summary = stats.Summarize();

        Assert.Equal(30, summary.TargetFps);
        Assert.Equal(0, summary.SlowFramePercent);
        Assert.True(summary.Passes);
    }

    [Fact]
    public void A_value_moves_to_its_target_in_a_fifth_of_a_second()
    {
        var tween = new Tween(0.2);
        Assert.Equal(0.2, tween.At(Ms(0)));
        Assert.False(tween.IsMoving(Ms(0)));

        tween.MoveTo(0.6, Ms(1000));

        Assert.Equal(TimeSpan.FromSeconds(0.2), Tween.Duration);
        Assert.Equal(0.6, tween.Target);
        Assert.Equal(0.2, tween.At(Ms(1000)), 9);
        Assert.Equal(0.4, tween.At(Ms(1100)), 9);
        Assert.Equal(0.5, tween.At(Ms(1150)), 9);
        Assert.Equal(0.6, tween.At(Ms(1200)), 9);
        Assert.Equal(0.6, tween.At(Ms(5000)), 9);
        Assert.True(tween.IsMoving(Ms(1100)));
        Assert.False(tween.IsMoving(Ms(1200)));
    }

    [Fact]
    public void A_new_target_starts_from_where_the_value_is()
    {
        var tween = new Tween(0);
        tween.MoveTo(1, Ms(0));

        tween.MoveTo(0, Ms(100));

        Assert.Equal(0.5, tween.At(Ms(100)), 9);
        Assert.Equal(0.25, tween.At(Ms(200)), 9);
        Assert.Equal(0, tween.At(Ms(300)), 9);
    }

    [Fact]
    public void The_same_target_again_does_not_restart_the_move()
    {
        var tween = new Tween(0);
        tween.MoveTo(1, Ms(0));

        tween.MoveTo(1, Ms(100));

        Assert.Equal(0.75, tween.At(Ms(150)), 9);
        Assert.False(tween.IsMoving(Ms(200)));
    }

    [Fact]
    public void A_value_can_be_set_without_moving()
    {
        var tween = new Tween(0);
        tween.MoveTo(1, Ms(0));

        tween.Set(0.3);

        Assert.Equal(0.3, tween.At(Ms(50)));
        Assert.Equal(0.3, tween.Target);
        Assert.False(tween.IsMoving(Ms(50)));
    }

    [Fact]
    public void A_clock_behind_the_start_shows_the_starting_value()
    {
        var tween = new Tween(0.2);
        tween.MoveTo(0.8, Ms(1000));

        Assert.Equal(0.2, tween.At(Ms(900)), 9);
    }

    [Theory]
    [InlineData(-100, 0.0, 0.0, 0.0)]
    [InlineData(0, 0.0, 0.0, 0.0)]
    [InlineData(250, 0.5, 0.0, 0.2777777778)]
    [InlineData(500, 1.0, 0.5, 0.5555555556)]
    [InlineData(650, 1.0, 1.0, 0.7222222222)]
    public void The_entrance_draws_the_outlines_then_shows_the_content(double elapsedMs, double outline, double content, double scan)
    {
        var elapsed = Ms(elapsedMs);

        Assert.Equal(outline, Entrance.OutlineProgress(elapsed), 9);
        Assert.Equal(content, Entrance.ContentOpacity(elapsed), 9);
        Assert.NotNull(Entrance.ScanPosition(elapsed));
        Assert.Equal(scan, Entrance.ScanPosition(elapsed)!.Value, 9);
        Assert.False(Entrance.IsDone(elapsed));
    }

    [Theory]
    [InlineData(900)]
    [InlineData(5000)]
    public void After_the_scan_line_has_passed_the_entrance_is_over(double elapsedMs)
    {
        var elapsed = Ms(elapsedMs);

        Assert.Equal(TimeSpan.FromSeconds(0.5), Entrance.Outline);
        Assert.Equal(1, Entrance.OutlineProgress(elapsed));
        Assert.Equal(1, Entrance.ContentOpacity(elapsed));
        Assert.Null(Entrance.ScanPosition(elapsed));
        Assert.True(Entrance.IsDone(elapsed));
    }
}
