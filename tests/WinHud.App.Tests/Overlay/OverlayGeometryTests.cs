using WinHud.App.Checks;
using WinHud.App.Overlay;
using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.App.Tests.Overlay;

public class OverlayGeometryTests
{
    // QHD 화면. 100%에서는 작업 표시줄이 48픽셀, 125%에서는 60픽셀이다.
    private static readonly PixelRect WorkArea100 = new(0, 0, 2560, 1392);
    private static readonly PixelRect WorkArea125 = new(0, 0, 2560, 1380);

    private static readonly OverlaySettings Compact = HudSettings.Default.Overlay;
    private static readonly OverlaySettings Tall = Compact with { Layout = OverlayLayout.Tall };

    [Fact]
    public void The_compact_overlay_keeps_its_height_and_stays_off_the_edge()
    {
        var window = new PixelRect(0, 0, 200, 202);

        Assert.Equal((2348, 120, 200, (int?)null), OverlayGeometry.Target(WorkArea100, window, 1.0, Compact));
    }

    [Fact]
    public void The_tall_overlay_fills_the_work_area_between_equal_gaps()
    {
        var window = new PixelRect(0, 0, 200, 580);

        Assert.Equal((2348, 120, 200, (int?)1152), OverlayGeometry.Target(WorkArea100, window, 1.0, Tall));
    }

    [Fact]
    public void At_125_percent_the_width_margin_and_gaps_grow_with_the_scale()
    {
        var window = new PixelRect(0, 0, 250, 1440);

        // 폭 200×1.25=250, 여백 12×1.25=15, 위아래 120×1.25=150.
        Assert.Equal((2295, 150, 250, (int?)1080), OverlayGeometry.Target(WorkArea125, window, 1.25, Tall));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(250)]
    [InlineData(160)]
    public void The_width_comes_from_the_scale_not_from_the_window_while_the_scale_changes(int staleWidth)
    {
        // 배율이 바뀌는 사이에 창은 잠시 예전 폭이다. 그 폭을 믿으면 오른쪽이 잘리거나 화면 밖으로 나간다.
        var window = new PixelRect(2348, 120, 2348 + staleWidth, 1272);

        var target = OverlayGeometry.Target(WorkArea125, window, 1.25, Tall);

        Assert.Equal(250, target.Width);
        Assert.Equal(2295, target.Left);
        Assert.Equal(2560 - 15, target.Left + target.Width);
    }

    [Fact]
    public void A_window_with_the_old_width_is_not_at_its_target()
    {
        var target = OverlayGeometry.Target(WorkArea125, new PixelRect(0, 0, 250, 1080), 1.25, Tall);
        WindowLook Look(PixelRect window) =>
            new(true, 0, window, WorkArea125, target.Left, target.Top, target.Width, target.Height, 1.25, OverlayLayout.Tall, 12);

        Assert.True(Look(new PixelRect(2295, 150, 2545, 1230)).IsAtTarget);
        Assert.False(Look(new PixelRect(2295, 150, 2495, 1230)).IsAtTarget);
        Assert.False(Look(new PixelRect(2295, 150, 2545, 1290)).IsAtTarget);
        Assert.False(Look(new PixelRect(2349, 150, 2599, 1230)).IsAtTarget);
    }
}
