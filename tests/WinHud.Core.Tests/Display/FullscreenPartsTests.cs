using WinHud.Core.Display;
using WinHud.Core.Online;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Display;

public class FullscreenPartsTests
{
    private static readonly TimeSpan Kst = TimeSpan.FromHours(9);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, Kst);
    private static readonly ThresholdSettings Limits = new(80, 95);

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Kst);

    private static AgendaItem Event(DateTimeOffset start, DateTimeOffset end) => new("회의", start, end, false);

    private static AgendaItem AllDay(string title, int fromDay, int toDay) => new(title, At(fromDay, 0), At(toDay, 0), true);

    [Fact]
    public void A_screen_of_the_reference_size_is_not_scaled()
    {
        Assert.Equal(new ScreenFit(1, 0, 0), ScreenFit.For(2560, 1440));
        Assert.Equal(2560, ScreenFit.ReferenceWidth);
        Assert.Equal(1440, ScreenFit.ReferenceHeight);
        Assert.Equal(480, ScreenFit.ColumnWidth);
        Assert.Equal(48, ScreenFit.BottomGap);
    }

    [Theory]
    [InlineData(1920, 1080, 0.75)]
    [InlineData(1280, 720, 0.5)]
    [InlineData(3840, 2160, 1.5)]
    [InlineData(2048, 1152, 0.8)]
    public void A_screen_of_the_same_shape_is_scaled_evenly(double width, double height, double scale)
    {
        var fit = ScreenFit.For(width, height);

        Assert.Equal(scale, fit.Scale, 9);
        Assert.Equal(0, fit.OffsetX, 9);
        Assert.Equal(0, fit.OffsetY, 9);
    }

    [Fact]
    public void A_wider_screen_keeps_the_layout_in_the_middle()
    {
        var fit = ScreenFit.For(3440, 1440);

        Assert.Equal(1, fit.Scale, 9);
        Assert.Equal(440, fit.OffsetX, 9);
        Assert.Equal(0, fit.OffsetY, 9);
    }

    [Fact]
    public void A_taller_screen_keeps_the_layout_in_the_middle()
    {
        var fit = ScreenFit.For(1920, 1200);

        Assert.Equal(0.75, fit.Scale, 9);
        Assert.Equal(0, fit.OffsetX, 9);
        Assert.Equal(60, fit.OffsetY, 9);
    }

    [Theory]
    [InlineData(0, 1440)]
    [InlineData(2560, 0)]
    [InlineData(-1, -1)]
    [InlineData(double.NaN, 1440)]
    [InlineData(double.PositiveInfinity, 1440)]
    public void An_unknown_size_leaves_the_layout_as_it_is(double width, double height)
    {
        Assert.Equal(new ScreenFit(1, 0, 0), ScreenFit.For(width, height));
    }

    [Theory]
    [InlineData(10.0, 20.0, 30.0, ThresholdLevel.Normal, "NORMAL")]
    [InlineData(79.9, 79.9, 79.9, ThresholdLevel.Normal, "NORMAL")]
    [InlineData(80.0, 20.0, 30.0, ThresholdLevel.Warn, "HIGH")]
    [InlineData(10.0, 94.9, 30.0, ThresholdLevel.Warn, "HIGH")]
    [InlineData(10.0, 20.0, 95.0, ThresholdLevel.Critical, "CRITICAL")]
    [InlineData(85.0, 99.0, 30.0, ThresholdLevel.Critical, "CRITICAL")]
    [InlineData(99.0, 85.0, 10.0, ThresholdLevel.Critical, "CRITICAL")]
    public void The_load_level_is_the_worst_of_the_three(double cpu, double gpu, double memory, ThresholdLevel expected, string word)
    {
        var level = LoadStatus.Worst(Limits, cpu, gpu, memory);

        Assert.Equal(expected, level);
        Assert.Equal(word, LoadStatus.Word(level));
    }

    [Fact]
    public void A_value_that_was_not_read_is_left_out_of_the_load_level()
    {
        Assert.Equal(ThresholdLevel.Warn, LoadStatus.Worst(Limits, null, 85.0, null));
        Assert.Equal(ThresholdLevel.Normal, LoadStatus.Worst(Limits, 10.0, null, double.NaN));
    }

    [Fact]
    public void Without_any_value_there_is_no_load_level()
    {
        Assert.Null(LoadStatus.Worst(Limits, null, null, null));
        Assert.Null(LoadStatus.Worst(Limits));
        Assert.Equal("—", LoadStatus.Word(null));
    }

    [Fact]
    public void An_event_sits_where_its_hours_are()
    {
        var timeline = AgendaTimeline.Build(new[] { Event(At(15, 9), At(15, 10, 30)), Event(At(15, 18), At(15, 21)) }, Now);

        Assert.Equal(ViewList.Of(new TimeBlock(0.375, 0.4375), new TimeBlock(0.75, 0.875)), timeline.Blocks);
        Assert.Equal(0.5, timeline.Now);
        Assert.Empty(timeline.AllDay);
    }

    [Fact]
    public void Events_are_placed_in_the_order_they_start()
    {
        var timeline = AgendaTimeline.Build(new[] { Event(At(15, 18), At(15, 21)), Event(At(15, 6), At(15, 9)) }, Now);

        Assert.Equal(ViewList.Of(new TimeBlock(0.25, 0.375), new TimeBlock(0.75, 0.875)), timeline.Blocks);
    }

    [Fact]
    public void An_event_that_crosses_midnight_is_cut_at_the_edges_of_the_day()
    {
        var timeline = AgendaTimeline.Build(new[] { Event(At(14, 21), At(15, 3)), Event(At(15, 21), At(16, 6)) }, Now);

        Assert.Equal(ViewList.Of(new TimeBlock(0, 0.125), new TimeBlock(0.875, 1)), timeline.Blocks);
    }

    [Fact]
    public void Events_of_another_day_are_left_out()
    {
        // 일정을 받은 뒤 날짜가 바뀌면 어제의 일정이 남아 있다.
        var items = new[] { Event(At(14, 9), At(14, 10)), Event(At(14, 23), At(15, 0)), Event(At(16, 0), At(16, 1)), AllDay("어제", 14, 15) };

        var timeline = AgendaTimeline.Build(items, Now);

        Assert.Empty(timeline.Blocks);
        Assert.Empty(timeline.AllDay);
    }

    [Fact]
    public void All_day_events_are_listed_apart_from_the_blocks()
    {
        var items = new[] { AllDay("연차", 15, 16), AllDay("출장", 14, 18), Event(At(15, 12), At(15, 18)) };

        var timeline = AgendaTimeline.Build(items, Now);

        Assert.Equal(ViewList.Of("연차", "출장"), timeline.AllDay);
        Assert.Equal(ViewList.Of(new TimeBlock(0.5, 0.75)), timeline.Blocks);
    }

    [Theory]
    [InlineData(0, 0, 0.0)]
    [InlineData(6, 0, 0.25)]
    [InlineData(18, 0, 0.75)]
    [InlineData(23, 59, 0.9993055555555556)]
    public void The_now_line_follows_the_clock(int hour, int minute, double expected)
    {
        var timeline = AgendaTimeline.Build(Array.Empty<AgendaItem>(), At(15, hour, minute));

        Assert.Equal(expected, timeline.Now, 9);
    }

    [Fact]
    public void The_day_is_the_one_on_the_screen_not_the_one_in_utc()
    {
        // 한국의 12월 15일 01시는 UTC로 12월 14일 16시다.
        var early = At(15, 1);

        var timeline = AgendaTimeline.Build(new[] { Event(At(15, 0, 30), At(15, 3)) }, early);

        Assert.Equal(ViewList.Of(new TimeBlock(0.5 / 24, 0.125)), timeline.Blocks);
        Assert.Equal(1.0 / 24, timeline.Now, 9);
    }

    [Fact]
    public void Lists_with_the_same_items_are_equal()
    {
        Assert.Equal(ViewList.Of(1, 2, 3), new ViewList<int>(new List<int> { 1, 2, 3 }));
        Assert.True(ViewList.Of("가", "나").Equals(ViewList.Of("가", "나")));
        Assert.False(ViewList.Of("가", "나").Equals(ViewList.Of("나", "가")));
        Assert.False(ViewList.Of(1, 2).Equals(ViewList.Of(1, 2, 3)));
        Assert.False(ViewList.Of(1).Equals(null));
        Assert.Equal(ViewList.Of(1, 2).GetHashCode(), ViewList.Of(3, 4).GetHashCode());
        Assert.Empty(ViewList<string>.Empty);
        Assert.Equal(2, ViewList.Of(5, 7).Count);
        Assert.Equal(7, ViewList.Of(5, 7)[1]);
    }

    [Fact]
    public void Records_that_hold_lists_compare_them_by_content()
    {
        var first = new ThermalPanel(ViewList.Of(new LabelValue("CPU", "58°")), null, false);
        var second = new ThermalPanel(ViewList.Of(new LabelValue("CPU", "58°")), null, false);

        Assert.Equal(first, second);
        Assert.NotEqual(first, second with { Rows = ViewList.Of(new LabelValue("CPU", "59°")) });
    }

    [Theory]
    [InlineData(0, 0, 0, "00:00:00")]
    [InlineData(9, 5, 7, "09:05:07")]
    [InlineData(23, 59, 59, "23:59:59")]
    public void The_full_screen_clock_shows_seconds(int hour, int minute, int second, string expected)
    {
        Assert.Equal(expected, DisplayFormat.ClockSeconds(new DateTimeOffset(2026, 12, 15, hour, minute, second, Kst)));
    }

    [Theory]
    [InlineData(0, "0시")]
    [InlineData(9, "9시")]
    [InlineData(13, "13시")]
    public void A_forecast_hour_is_written_in_korean(int hour, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Hour(At(15, hour)));
    }

    [Theory]
    [InlineData(0.0, "0.0%")]
    [InlineData(1.26, "1.3%")]
    [InlineData(12.34, "12.3%")]
    [InlineData(100.0, "100.0%")]
    [InlineData(-3.0, "0.0%")]
    public void A_small_percent_keeps_one_decimal(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.PercentFine(value));
    }

    [Theory]
    [InlineData(0.4, "0 ms")]
    [InlineData(11.6, "12 ms")]
    [InlineData(-1.0, "0 ms")]
    public void Ping_is_a_whole_number_of_milliseconds(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Milliseconds(value));
    }

    [Theory]
    [InlineData(0.0, "0 RPM")]
    [InlineData(1234.4, "1234 RPM")]
    [InlineData(-5.0, "0 RPM")]
    public void Fan_speed_is_a_whole_number(double value, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Rpm(value));
    }

    [Theory]
    [InlineData(0.0, 0.0, "0.0 / 0.0 B")]
    [InlineData(512.0, 1000.0, "512 / 1000 B")]
    [InlineData(512.0, 2048.0, "0.5 / 2.0 KB")]
    [InlineData(14066010522.0, 34252364186.0, "13.1 / 31.9 GB")]
    [InlineData(3435973837.0, 12884901888.0, "3.2 / 12.0 GB")]
    [InlineData(442381631488.0, 999653638144.0, "412 / 931 GB")]
    [InlineData(107374182400.0, 999653638144.0, "100 / 931 GB")]
    [InlineData(1319413953331.0, 1979120929997.0, "1.2 / 1.8 TB")]
    [InlineData(-10.0, 2048.0, "0.0 / 2.0 KB")]
    public void Sizes_share_the_unit_of_the_total(double used, double total, string expected)
    {
        Assert.Equal(expected, DisplayFormat.Sizes(used, total));
    }

    [Fact]
    public void A_total_past_the_largest_unit_stays_in_it()
    {
        Assert.Equal("1024 / 2048 TB", DisplayFormat.Sizes(1024.0 * 1024 * 1024 * 1024 * 1024, 2048.0 * 1024 * 1024 * 1024 * 1024));
    }
}
