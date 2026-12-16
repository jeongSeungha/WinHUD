using WinHud.Core.Display;

namespace WinHud.Core.Tests.Display;

public class FullscreenRuleTests
{
    private static readonly PixelRect Monitor = new(0, 0, 2560, 1440);

    private static ForegroundWindowInfo Window(PixelRect rect, string className = "Chrome_WidgetWin_1", bool own = false) =>
        new(rect, Monitor, className, own);

    [Fact]
    public void A_window_that_fills_its_monitor_is_a_fullscreen_app()
    {
        Assert.True(FullscreenRule.IsFullscreenApp(Window(Monitor)));
    }

    [Fact]
    public void A_window_that_fills_a_second_monitor_is_a_fullscreen_app()
    {
        var second = new PixelRect(2560, 0, 5120, 1440);

        Assert.True(FullscreenRule.IsFullscreenApp(new ForegroundWindowInfo(second, second, "ApplicationFrameWindow", false)));
    }

    [Fact]
    public void Our_own_window_is_not_another_app()
    {
        Assert.False(FullscreenRule.IsFullscreenApp(Window(Monitor, own: true)));
    }

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    [InlineData("progman")]
    public void The_desktop_and_the_taskbar_are_not_fullscreen_apps(string className)
    {
        Assert.False(FullscreenRule.IsFullscreenApp(Window(Monitor, className)));
    }

    [Fact]
    public void A_maximized_window_is_not_fullscreen()
    {
        // 최대화한 창은 테두리만큼 모니터 밖으로 나가고 작업 표시줄은 덮지 않는다.
        Assert.False(FullscreenRule.IsFullscreenApp(Window(new PixelRect(-8, -8, 2568, 1400))));
    }

    [Fact]
    public void A_maximized_window_over_a_hidden_taskbar_is_not_fullscreen()
    {
        Assert.False(FullscreenRule.IsFullscreenApp(Window(new PixelRect(-8, -8, 2568, 1448))));
    }

    [Fact]
    public void An_ordinary_window_is_not_fullscreen()
    {
        Assert.False(FullscreenRule.IsFullscreenApp(Window(new PixelRect(100, 100, 1300, 900))));
    }

    [Fact]
    public void No_foreground_window_is_not_fullscreen()
    {
        Assert.False(FullscreenRule.IsFullscreenApp(null));
    }
}
