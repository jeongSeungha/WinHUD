using WinHud.Core.Display;
using WinHud.Core.Settings;

namespace WinHud.Core.Tests.Display;

public class OverlayPlacementTests
{
    // QHD 화면에서 아래쪽 작업 표시줄 48을 뺀 영역.
    private static readonly ScreenRect WorkArea = new(0, 0, 2560, 1392);

    [Fact]
    public void The_right_edge_puts_the_overlay_against_the_right_side()
    {
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Right, 120, 0, 200, 500);

        Assert.Equal(new ScreenPoint(2360, 120), position);
    }

    [Fact]
    public void The_left_edge_puts_the_overlay_against_the_left_side()
    {
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Left, 120, 0, 200, 500);

        Assert.Equal(new ScreenPoint(0, 120), position);
    }

    [Fact]
    public void The_margin_keeps_the_overlay_away_from_the_right_edge()
    {
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Right, 120, 12, 200, 500);

        Assert.Equal(new ScreenPoint(2348, 120), position);
    }

    [Fact]
    public void The_margin_keeps_the_overlay_away_from_the_left_edge()
    {
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Left, 120, 12, 200, 500);

        Assert.Equal(new ScreenPoint(12, 120), position);
    }

    [Fact]
    public void The_position_is_relative_to_the_work_area_not_the_screen()
    {
        // 작업 표시줄이 위에 있을 때와 왼쪽에 있을 때.
        var taskbarOnTop = new ScreenRect(0, 48, 2560, 1392);
        var taskbarOnLeft = new ScreenRect(48, 0, 2512, 1440);

        Assert.Equal(new ScreenPoint(2360, 168), OverlayPlacement.Position(taskbarOnTop, OverlayEdge.Right, 120, 0, 200, 500));
        Assert.Equal(new ScreenPoint(48, 120), OverlayPlacement.Position(taskbarOnLeft, OverlayEdge.Left, 120, 0, 200, 500));
        Assert.Equal(new ScreenPoint(60, 120), OverlayPlacement.Position(taskbarOnLeft, OverlayEdge.Left, 120, 12, 200, 500));
        Assert.Equal(new ScreenPoint(2360, 120), OverlayPlacement.Position(taskbarOnLeft, OverlayEdge.Right, 120, 0, 200, 500));
    }

    [Theory]
    [InlineData(892, 892)]
    [InlineData(893, 892)]
    [InlineData(10000, 892)]
    public void An_overlay_that_would_run_off_the_bottom_is_moved_up(int offsetY, int expectedTop)
    {
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Right, offsetY, 0, 200, 500);

        Assert.Equal(new ScreenPoint(2360, expectedTop), position);
    }

    [Fact]
    public void An_overlay_taller_than_the_work_area_starts_at_its_top()
    {
        var workArea = new ScreenRect(0, 48, 2560, 1392);

        var position = OverlayPlacement.Position(workArea, OverlayEdge.Right, 120, 0, 200, 2000);

        Assert.Equal(new ScreenPoint(2360, 48), position);
    }

    [Fact]
    public void The_overlay_is_two_hundred_units_wide()
    {
        Assert.Equal(200, OverlayPlacement.Width);
    }

    [Theory]
    [InlineData(120, 1152)]
    [InlineData(0, 1392)]
    public void The_tall_overlay_leaves_the_same_gap_above_and_below(int offsetY, int expectedHeight)
    {
        var height = OverlayPlacement.TallHeight(WorkArea, offsetY, 500);

        Assert.Equal(expectedHeight, height);
        Assert.Equal(WorkArea.Height - offsetY, offsetY + height);
    }

    [Fact]
    public void The_tall_overlay_does_not_reach_the_taskbar()
    {
        var height = OverlayPlacement.TallHeight(WorkArea, 120, 500);
        var position = OverlayPlacement.Position(WorkArea, OverlayEdge.Right, 120, 12, 200, height);

        Assert.Equal(new ScreenPoint(2348, 120), position);
        Assert.Equal(WorkArea.Bottom - 120, position.Top + height);
    }

    [Theory]
    [InlineData(120)]
    [InlineData(10000)]
    public void A_short_work_area_keeps_the_tall_overlay_at_its_minimum_height(int offsetY)
    {
        var workArea = new ScreenRect(0, 0, 1280, 600);

        var height = OverlayPlacement.TallHeight(workArea, offsetY, 500);
        var position = OverlayPlacement.Position(workArea, OverlayEdge.Right, offsetY, 12, 200, height);

        Assert.Equal(500, height);
        Assert.Equal(new ScreenPoint(1068, 100), position);
    }
}
